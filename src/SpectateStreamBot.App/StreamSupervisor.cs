using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Core.StateMachine;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;
using SpectateStreamBot.Infrastructure.Riot;

namespace SpectateStreamBot.App;

public sealed class StreamSupervisor
{
    private readonly IRiotAccountClient _accountClient;
    private readonly IRiotSpectatorClient _spectatorClient;
    private readonly IRiotMatchClient _matchClient;
    private readonly IObsController _obsController;
    private readonly ITwitchController _twitchController;
    private readonly ILeagueSpectatorLauncher _leagueLauncher;
    private readonly IOverlayStateWriter _overlayWriter;
    private readonly IBetweenGamesScenePreparer _betweenGamesScenePreparer;
    private readonly IMatchRepository _matchRepository;
    private readonly CameraFollowService _cameraFollowService;
    private readonly ISystemClock _clock;
    private readonly RiotOptions _riotOptions;
    private readonly ObsOptions _obsOptions;
    private readonly LeagueOptions _leagueOptions;
    private readonly StreamOptions _streamOptions;
    private readonly ILogger<StreamSupervisor> _logger;
    private readonly StreamSupervisorStateMachine _stateMachine = new();

    private RiotId? _target;
    private string? _targetPuuid;
    private StreamSession? _currentSession;
    private DateTimeOffset? _betweenGamesSince;
    private long? _currentLaunchGameId;
    private int _currentLaunchAttempts;
    private Task? _cameraFollowTask;
    private long? _cameraFollowGameId;
    private bool _cameraFollowSucceeded;
    private bool _streamActive;
    private TimeSpan _nextDelay;
    private const int MaxLaunchAttemptsPerGame = 3;

    public StreamSupervisor(
        IRiotAccountClient accountClient,
        IRiotSpectatorClient spectatorClient,
        IRiotMatchClient matchClient,
        IObsController obsController,
        ITwitchController twitchController,
        ILeagueSpectatorLauncher leagueLauncher,
        IOverlayStateWriter overlayWriter,
        IBetweenGamesScenePreparer betweenGamesScenePreparer,
        IMatchRepository matchRepository,
        CameraFollowService cameraFollowService,
        ISystemClock clock,
        IOptions<RiotOptions> riotOptions,
        IOptions<ObsOptions> obsOptions,
        IOptions<LeagueOptions> leagueOptions,
        IOptions<StreamOptions> streamOptions,
        ILogger<StreamSupervisor> logger)
    {
        _accountClient = accountClient;
        _spectatorClient = spectatorClient;
        _matchClient = matchClient;
        _obsController = obsController;
        _twitchController = twitchController;
        _leagueLauncher = leagueLauncher;
        _overlayWriter = overlayWriter;
        _betweenGamesScenePreparer = betweenGamesScenePreparer;
        _matchRepository = matchRepository;
        _cameraFollowService = cameraFollowService;
        _clock = clock;
        _riotOptions = riotOptions.Value;
        _obsOptions = obsOptions.Value;
        _leagueOptions = leagueOptions.Value;
        _streamOptions = streamOptions.Value;
        _logger = logger;
        _nextDelay = TimeSpan.FromSeconds(Math.Max(1, _riotOptions.PollSeconds));
    }

    public BotState CurrentState => _stateMachine.CurrentState;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _stateMachine.Apply(BotEvent.StartRequested, _clock.Now);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(cancellationToken);
                _nextDelay = TimeSpan.FromSeconds(Math.Max(1, _riotOptions.PollSeconds));
            }
            catch (RiotRateLimitedException ex)
            {
                _nextDelay = ex.RetryAfter ?? TimeSpan.FromSeconds(Math.Max(30, _riotOptions.PollSeconds));
                _logger.LogWarning("Riot API rate limited polling. Retrying after {Delay}.", _nextDelay);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _stateMachine.Apply(BotEvent.RecoverableErrorOccurred, _clock.Now);
                _logger.LogWarning(ex, "Recoverable supervisor error.");
                await TrySetSceneAsync(_obsOptions.SceneError, cancellationToken);
                _nextDelay = TimeSpan.FromSeconds(30);
                _stateMachine.Apply(BotEvent.RetryReady, _clock.Now);
            }

            await _clock.DelayAsync(_nextDelay, cancellationToken);
        }
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        if (_stateMachine.CurrentState == BotState.OfflineIdle)
        {
            _stateMachine.Apply(BotEvent.StartRequested, _clock.Now);
        }

        await EnsureTargetResolvedAsync(cancellationToken);
        ActiveGame? activeGame = await _spectatorClient.GetActiveGameAsync(_targetPuuid!, cancellationToken);

        if (_currentSession is null && _betweenGamesSince is null)
        {
            if (activeGame is null)
            {
                await WriteIdleAsync(cancellationToken);
                return;
            }

            await StartGameAsync(activeGame, cancellationToken);
            return;
        }

        if (_currentSession is not null)
        {
            if (activeGame is not null && activeGame.GameId == _currentSession.ActiveGame.GameId)
            {
                SpectatorSessionState sessionState = _leagueLauncher.GetSessionState(_currentSession);
                if (sessionState is SpectatorSessionState.Failed or SpectatorSessionState.Exited
                    || !_leagueLauncher.IsSessionRunning(_currentSession))
                {
                    _logger.LogWarning(
                        "Spectator session for game {GameId} is {SessionState}.",
                        _currentSession.ActiveGame.GameId,
                        sessionState);
                    await TryStopSpectatorSessionAsync(_currentSession, cancellationToken);
                    ClearCurrentSession();

                    if (_currentLaunchAttempts < MaxLaunchAttemptsPerGame)
                    {
                        await StartGameAsync(activeGame, cancellationToken);
                        return;
                    }

                    throw new InvalidOperationException(
                        $"Spectator process exited after {MaxLaunchAttemptsPerGame} launch attempts for game {activeGame.GameId}.");
                }

                await WriteInGameAsync(activeGame, cancellationToken);
                EnsureCameraFollowStarted(activeGame, cancellationToken);
                return;
            }

            if (activeGame is null)
            {
                SpectatorSessionState sessionState = _leagueLauncher.GetSessionState(_currentSession);
                if (sessionState == SpectatorSessionState.Running)
                {
                    _logger.LogInformation(
                        "Riot no longer reports active game {GameId}, but spectator replay is still running. Keeping in-game scene until spectator end.",
                        _currentSession.ActiveGame.GameId);
                    await TrySetSceneAsync(_obsOptions.SceneInGame, cancellationToken);
                    await WriteInGameAsync(_currentSession.ActiveGame, cancellationToken);
                    return;
                }

                _logger.LogInformation(
                    "Spectator replay for game {GameId} is {SessionState}; finishing stream session.",
                    _currentSession.ActiveGame.GameId,
                    sessionState);
            }

            await FinishGameAsync(cancellationToken);
            return;
        }

        await ContinueBetweenGamesAsync(activeGame, cancellationToken);
    }

    private async Task EnsureTargetResolvedAsync(CancellationToken cancellationToken)
    {
        if (_targetPuuid is not null)
        {
            return;
        }

        _target = new RiotId(_riotOptions.GameName, _riotOptions.TagLine);
        _targetPuuid = await _accountClient.ResolvePuuidAsync(_target, cancellationToken);
    }

    private async Task StartGameAsync(ActiveGame activeGame, CancellationToken cancellationToken)
    {
        if (_currentLaunchGameId != activeGame.GameId)
        {
            _currentLaunchGameId = activeGame.GameId;
            _currentLaunchAttempts = 0;
            ResetCameraFollowState();
        }

        while (_currentLaunchAttempts < MaxLaunchAttemptsPerGame)
        {
            _currentLaunchAttempts++;
            await StartGameAttemptAsync(activeGame, cancellationToken);
            if (_leagueLauncher.IsSessionRunning(_currentSession!))
            {
                await CompleteStartedGameAsync(activeGame, cancellationToken);
                return;
            }

            _logger.LogWarning(
                "Spectator process exited immediately after launch for game {GameId}. Attempt {Attempt}/{MaxAttempts}.",
                activeGame.GameId,
                _currentLaunchAttempts,
                MaxLaunchAttemptsPerGame);
            _currentSession = null;
        }

        throw new InvalidOperationException(
            $"Spectator process exited immediately after {MaxLaunchAttemptsPerGame} launch attempts for game {activeGame.GameId}.");
    }

    private async Task StartGameAttemptAsync(ActiveGame activeGame, CancellationToken cancellationToken)
    {
        _betweenGamesSince = null;
        _stateMachine.Apply(BotEvent.ActiveGameFound, _clock.Now);
        await TrySetSceneAsync(_obsOptions.SceneLoading, cancellationToken);
        await WriteOverlayAsync("loading", activeGame, null, null, null, cancellationToken);

        _stateMachine.Apply(BotEvent.LaunchRequested, _clock.Now);
        _logger.LogInformation("Launching spectator for game {GameId} on {PlatformId}.", activeGame.GameId, activeGame.PlatformId);
        _currentSession = await _leagueLauncher.LaunchAsync(activeGame, _target, _targetPuuid, cancellationToken);
        _logger.LogInformation("Spectator launch accepted. Session={SessionId}; ProcessId={ProcessId}.", _currentSession.SessionId, _currentSession.ProcessId);
        _stateMachine.Apply(BotEvent.SpectatorLaunched, _clock.Now);
    }

    private async Task CompleteStartedGameAsync(ActiveGame activeGame, CancellationToken cancellationToken)
    {
        await EnsureStreamStartedAsync(cancellationToken);

        _stateMachine.Apply(BotEvent.StreamStarted, _clock.Now);
        _logger.LogInformation("Switching OBS to in-game scene.");
        await TrySetSceneAsync(_obsOptions.SceneInGame, cancellationToken);
        await _twitchController.UpdateChannelMetadataAsync(
            _target is null ? "Spectating League of Legends" : $"Spectating {_target}",
            null,
            cancellationToken);
        await WriteInGameAsync(activeGame, cancellationToken);
        EnsureCameraFollowStarted(activeGame, cancellationToken);
    }

    private async Task FinishGameAsync(CancellationToken cancellationToken)
    {
        StreamSession finishedSession = _currentSession
            ?? throw new InvalidOperationException("Cannot finish a game without an active stream session.");
        ResetCameraFollowState();
        _stateMachine.Apply(BotEvent.ActiveGameMissing, _clock.Now);
        await TryStopSpectatorSessionAsync(finishedSession, cancellationToken);
        await WriteOverlayAsync("postgame", finishedSession.ActiveGame, null, null, null, cancellationToken);

        _stateMachine.Apply(BotEvent.PostgameRequested, _clock.Now);
        MatchSummary? lastGame = await FetchAndSaveLastGameAsync(cancellationToken);
        IReadOnlyList<MatchSummary> recent = _target is null
            ? Array.Empty<MatchSummary>()
            : await _matchRepository.GetRecentAsync(_target, 10, cancellationToken);

        RollingStats rollingStats = RollingStatsCalculator.FromRecent(recent);
        _stateMachine.Apply(BotEvent.PostgameFetched, _clock.Now);
        await WriteOverlayAsync("postgame", finishedSession.ActiveGame, lastGame, rollingStats, null, cancellationToken);

        _currentSession = null;
        await TryPrepareBetweenGamesSceneAsync(lastGame, cancellationToken);
        _betweenGamesSince = _clock.Now;
        await TrySetSceneAsync(_obsOptions.SceneBetweenGames, cancellationToken);
        await WriteOverlayAsync("between_games", null, lastGame, rollingStats, null, cancellationToken);
    }

    private void EnsureCameraFollowStarted(ActiveGame activeGame, CancellationToken cancellationToken)
    {
        if (_cameraFollowSucceeded)
        {
            return;
        }

        if (_cameraFollowGameId == activeGame.GameId && _cameraFollowTask is { IsCompleted: false })
        {
            return;
        }

        _cameraFollowGameId = activeGame.GameId;
        GameParticipant? targetParticipant = activeGame.Participants
            .FirstOrDefault(participant => string.Equals(participant.Puuid, _targetPuuid, StringComparison.Ordinal));
        _cameraFollowTask = RunCameraFollowAsync(activeGame.GameId, targetParticipant, cancellationToken);
    }

    private async Task RunCameraFollowAsync(
        long gameId,
        GameParticipant? targetParticipant,
        CancellationToken cancellationToken)
    {
        try
        {
            bool applied = await _cameraFollowService.TryApplyInitialCameraAsync(
                targetParticipant,
                _target,
                _leagueOptions.PreferDirectedCamera,
                _leagueOptions.TargetFollowEnabled,
                cancellationToken);

            if (_cameraFollowGameId == gameId)
            {
                _cameraFollowSucceeded = applied;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Camera follow task failed for game {GameId}.", gameId);
        }
    }

    private void ResetCameraFollowState()
    {
        _cameraFollowTask = null;
        _cameraFollowGameId = null;
        _cameraFollowSucceeded = false;
    }

    private void ClearCurrentSession()
    {
        _currentSession = null;
        ResetCameraFollowState();
    }

    private async Task TryStopSpectatorSessionAsync(StreamSession session, CancellationToken cancellationToken)
    {
        try
        {
            await _leagueLauncher.StopSessionAsync(session, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to stop spectator session for game {GameId}.", session.ActiveGame.GameId);
        }
    }

    private async Task ContinueBetweenGamesAsync(ActiveGame? activeGame, CancellationToken cancellationToken)
    {
        if (activeGame is not null)
        {
            await StartGameAsync(activeGame, cancellationToken);
            return;
        }

        TimeSpan elapsed = _clock.Now - (_betweenGamesSince ?? _clock.Now);
        if (elapsed >= TimeSpan.FromSeconds(_streamOptions.IdleTimeoutSeconds))
        {
            _stateMachine.Apply(BotEvent.IdleTimeoutExpired, _clock.Now);
            await _obsController.StopStreamAsync(cancellationToken);
            _streamActive = false;
            _stateMachine.Apply(BotEvent.StreamStopped, _clock.Now);
            await TrySetSceneAsync(_obsOptions.SceneIdle, cancellationToken);
            _betweenGamesSince = null;
            await WriteIdleAsync(cancellationToken);
            return;
        }

        await WriteOverlayAsync("between_games", null, null, null, null, cancellationToken);
    }

    private async Task EnsureStreamStartedAsync(CancellationToken cancellationToken)
    {
        if (_streamActive)
        {
            return;
        }

        ObsStreamStatus? status = await TryGetStreamStatusAsync(cancellationToken);
        if (status?.OutputActive == true)
        {
            _logger.LogInformation("OBS stream is already active.");
            _streamActive = true;
            return;
        }

        try
        {
            _logger.LogInformation("Starting OBS stream.");
            await _obsController.StartStreamAsync(cancellationToken);
            _streamActive = true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            status = await TryGetStreamStatusAsync(cancellationToken);
            if (status?.OutputActive == true)
            {
                _logger.LogWarning(ex, "OBS StartStream failed, but OBS reports the stream is active. Continuing.");
                _streamActive = true;
                return;
            }

            throw;
        }
    }

    private async Task<ObsStreamStatus?> TryGetStreamStatusAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _obsController.GetStreamStatusAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to read OBS stream status.");
            return null;
        }
    }

    private async Task<MatchSummary?> FetchAndSaveLastGameAsync(CancellationToken cancellationToken)
    {
        if (_target is null || _targetPuuid is null)
        {
            return null;
        }

        IReadOnlyList<string> matchIds = await _matchClient.GetRecentMatchIdsAsync(_targetPuuid, 10, cancellationToken);
        foreach (string matchId in matchIds)
        {
            MatchSummary? summary = await _matchClient.GetMatchSummaryAsync(matchId, _target, _targetPuuid, cancellationToken);
            if (summary is null)
            {
                continue;
            }

            await _matchRepository.SaveAsync(summary, cancellationToken);
            return summary;
        }

        return null;
    }

    private Task WriteIdleAsync(CancellationToken cancellationToken) =>
        WriteOverlayAsync("idle", null, null, null, null, cancellationToken);

    private Task WriteInGameAsync(ActiveGame activeGame, CancellationToken cancellationToken) =>
        WriteOverlayAsync("ingame", activeGame, null, null, null, cancellationToken);

    private async Task TrySetSceneAsync(string sceneName, CancellationToken cancellationToken)
    {
        try
        {
            await _obsController.SetSceneAsync(sceneName, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to switch OBS scene to {SceneName}.", sceneName);
        }
    }

    private async Task TryPrepareBetweenGamesSceneAsync(MatchSummary? lastGame, CancellationToken cancellationToken)
    {
        RiotId target = _target ?? new RiotId(_riotOptions.GameName, _riotOptions.TagLine);
        try
        {
            bool prepared = await _betweenGamesScenePreparer.PrepareAsync(target, lastGame, cancellationToken);
            if (!prepared)
            {
                _logger.LogWarning("Between-games scene preparation did not complete. Switching OBS anyway.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Between-games scene preparation failed. Switching OBS anyway.");
        }
    }

    private Task WriteOverlayAsync(
        string status,
        ActiveGame? activeGame,
        MatchSummary? lastGame,
        RollingStats? rollingStats,
        string? error,
        CancellationToken cancellationToken)
    {
        RiotId target = _target ?? new RiotId(_riotOptions.GameName, _riotOptions.TagLine);
        GameParticipant? participant = activeGame?.Participants
            .FirstOrDefault(value => string.Equals(value.Puuid, _targetPuuid, StringComparison.Ordinal));

        OverlayState state = new(
            status,
            target,
            participant?.ChampionName,
            activeGame is null ? null : $"Queue {activeGame.GameQueueConfigId}",
            activeGame is null ? null : _clock.Now - activeGame.GameStartTime,
            activeGame?.Participants ?? Array.Empty<GameParticipant>(),
            lastGame,
            rollingStats,
            error);

        return _overlayWriter.WriteAsync(state, cancellationToken);
    }
}
