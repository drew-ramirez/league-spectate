using SpectateStreamBot.App;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Core.StateMachine;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;
using Xunit;

namespace SpectateStreamBot.App.Tests;

public sealed class WorkerLoopTests
{
    [Fact]
    public void Program_TypeExists()
    {
        Assert.Equal("SpectateStreamBot.App.Program", typeof(Program).FullName);
    }

    [Fact]
    public async Task RunOnceAsync_WithActiveGame_LaunchesAndStartsStream()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        MockObsController obsController = new();
        MockLeagueLauncher launcher = new();
        MockOverlayWriter overlayWriter = new();
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            new MockBetweenGamesScenePreparer(),
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(BotState.InGame, supervisor.CurrentState);
        Assert.Equal(1, launcher.LaunchCount);
        Assert.Equal(1, obsController.StartCount);
        Assert.Contains("LoadingIntoGame", obsController.SceneHistory);
        Assert.Contains("InGame", obsController.SceneHistory);
        Assert.Contains(overlayWriter.States, state => state.Status == "loading");
        Assert.Contains(overlayWriter.States, state => state.Status == "ingame");
        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task RunOnceAsync_WithAlreadyActiveObsStream_SkipsStartAndSwitchesInGame()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        MockObsController obsController = new() { StreamActive = true };
        MockLeagueLauncher launcher = new();
        MockOverlayWriter overlayWriter = new();
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            new MockBetweenGamesScenePreparer(),
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(0, obsController.StartCount);
        Assert.Contains("InGame", obsController.SceneHistory);
        Assert.Contains(overlayWriter.States, state => state.Status == "ingame");
    }

    [Fact]
    public async Task RunOnceAsync_WhenFirstSpectatorProcessDies_RetriesBeforeStartingObs()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        MockObsController obsController = new();
        MockLeagueLauncher launcher = new();
        launcher.SessionRunningResults.Enqueue(false);
        launcher.SessionRunningResults.Enqueue(true);
        MockOverlayWriter overlayWriter = new();
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            new MockBetweenGamesScenePreparer(),
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(2, launcher.LaunchCount);
        Assert.Equal(1, obsController.StartCount);
        Assert.Equal(BotState.InGame, supervisor.CurrentState);
    }

    [Fact]
    public async Task RunOnceAsync_WhenSpectatorDownloadFailsWhileGameIsActive_StopsAndRelaunches()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        MockObsController obsController = new();
        MockLeagueLauncher launcher = new();
        MockOverlayWriter overlayWriter = new();
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            new MockBetweenGamesScenePreparer(),
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);
        launcher.SessionState = SpectatorSessionState.Failed;

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(2, launcher.LaunchCount);
        Assert.Equal(1, launcher.StopCount);
        Assert.Equal(BotState.InGame, supervisor.CurrentState);
    }

    [Fact]
    public async Task RunOnceAsync_WhenRiotGameEndsButSpectatorIsStillRunning_KeepsInGameScene()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        MockObsController obsController = new();
        MockLeagueLauncher launcher = new() { SessionState = SpectatorSessionState.Running };
        MockOverlayWriter overlayWriter = new();
        MockBetweenGamesScenePreparer betweenGamesScenePreparer = new();
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            betweenGamesScenePreparer,
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);
        obsController.SceneHistory.Clear();
        overlayWriter.States.Clear();
        spectatorClient.ActiveGame = null;

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(BotState.InGame, supervisor.CurrentState);
        Assert.Contains("InGame", obsController.SceneHistory);
        Assert.DoesNotContain("PostGameSummary", obsController.SceneHistory);
        Assert.DoesNotContain("BetweenGames", obsController.SceneHistory);
        Assert.Contains(overlayWriter.States, state => state.Status == "ingame");
        Assert.Equal(0, launcher.StopCount);
        Assert.Equal(0, betweenGamesScenePreparer.PrepareCount);
    }

    [Fact]
    public async Task RunOnceAsync_WhenRiotGameEndsAndSpectatorReplayFinished_SwitchesBetweenGamesAndStopsSpectator()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        List<string> events = new();
        MockObsController obsController = new(events);
        MockLeagueLauncher launcher = new();
        MockOverlayWriter overlayWriter = new();
        MockBetweenGamesScenePreparer betweenGamesScenePreparer = new(events);
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            betweenGamesScenePreparer,
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);
        obsController.SceneHistory.Clear();
        overlayWriter.States.Clear();
        spectatorClient.ActiveGame = null;
        launcher.SessionState = SpectatorSessionState.Finished;

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, launcher.StopCount);
        Assert.Equal(1, betweenGamesScenePreparer.PrepareCount);
        Assert.DoesNotContain("PostGameSummary", obsController.SceneHistory);
        Assert.Contains("BetweenGames", obsController.SceneHistory);
        Assert.True(events.IndexOf("prepare") < events.IndexOf("scene:BetweenGames"));
        Assert.Contains(overlayWriter.States, state => state.Status == "postgame");
        Assert.Contains(overlayWriter.States, state => state.Status == "between_games");
    }

    [Fact]
    public async Task RunOnceAsync_WhenBetweenGamesPreparationFails_StillSwitchesBetweenGames()
    {
        ActiveGame activeGame = CreateActiveGame();
        MockRiotSpectatorClient spectatorClient = new(activeGame);
        MockObsController obsController = new();
        MockLeagueLauncher launcher = new();
        MockOverlayWriter overlayWriter = new();
        MockBetweenGamesScenePreparer betweenGamesScenePreparer = new() { Result = false };
        MockClock clock = new(DateTimeOffset.UnixEpoch.AddMinutes(10));
        StreamSupervisor supervisor = new(
            new MockRiotAccountClient(),
            spectatorClient,
            new MockRiotMatchClient(),
            obsController,
            new MockTwitchController(),
            launcher,
            overlayWriter,
            betweenGamesScenePreparer,
            new MockMatchRepository(),
            new CameraFollowService(new MockWindowController(), NullLogger<CameraFollowService>.Instance),
            clock,
            Options.Create(new RiotOptions { GameName = "FriendName", TagLine = "NA1", PollSeconds = 1 }),
            Options.Create(new ObsOptions()),
            Options.Create(new LeagueOptions()),
            Options.Create(new StreamOptions()),
            NullLogger<StreamSupervisor>.Instance);

        await supervisor.RunOnceAsync(CancellationToken.None);
        obsController.SceneHistory.Clear();
        spectatorClient.ActiveGame = null;
        launcher.SessionState = SpectatorSessionState.Finished;

        await supervisor.RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, betweenGamesScenePreparer.PrepareCount);
        Assert.DoesNotContain("PostGameSummary", obsController.SceneHistory);
        Assert.Contains("BetweenGames", obsController.SceneHistory);
    }

    private static ActiveGame CreateActiveGame() =>
        new(
            123,
            "NA1",
            420,
            DateTimeOffset.UnixEpoch,
            TimeSpan.FromMinutes(3),
            "spectator.na1.lol.pvp.net:8080",
            "encryption-key",
            [new GameParticipant("target-puuid", "FriendName", "Lux", 99, 100, 0)]);

    private sealed class MockRiotAccountClient : IRiotAccountClient
    {
        public Task<string> ResolvePuuidAsync(RiotId riotId, CancellationToken cancellationToken) =>
            Task.FromResult("target-puuid");
    }

    private sealed class MockRiotSpectatorClient : IRiotSpectatorClient
    {
        public MockRiotSpectatorClient(ActiveGame? activeGame)
        {
            ActiveGame = activeGame;
        }

        public ActiveGame? ActiveGame { get; set; }

        public Task<ActiveGame?> GetActiveGameAsync(string puuid, CancellationToken cancellationToken) =>
            Task.FromResult(ActiveGame);
    }

    private sealed class MockRiotMatchClient : IRiotMatchClient
    {
        public Task<IReadOnlyList<string>> GetRecentMatchIdsAsync(string puuid, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

        public Task<MatchSummary?> GetMatchSummaryAsync(string matchId, RiotId riotId, string targetPuuid, CancellationToken cancellationToken) =>
            Task.FromResult<MatchSummary?>(null);
    }

    private sealed class MockObsController : IObsController
    {
        private readonly List<string>? _events;

        public MockObsController(List<string>? events = null)
        {
            _events = events;
        }

        public List<string> SceneHistory { get; } = new();

        public int StartCount { get; private set; }

        public bool StreamActive { get; set; }

        public Task SetSceneAsync(string sceneName, CancellationToken cancellationToken)
        {
            SceneHistory.Add(sceneName);
            _events?.Add($"scene:{sceneName}");
            return Task.CompletedTask;
        }

        public Task StartStreamAsync(CancellationToken cancellationToken)
        {
            StartCount++;
            StreamActive = true;
            return Task.CompletedTask;
        }

        public Task StopStreamAsync(CancellationToken cancellationToken)
        {
            StreamActive = false;
            return Task.CompletedTask;
        }

        public Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new ObsStreamStatus(StreamActive, false, TimeSpan.Zero, 0, 0, 0));

        public Task<bool> EnsureSceneExistsAsync(string sceneName, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class MockBetweenGamesScenePreparer : IBetweenGamesScenePreparer
    {
        private readonly List<string>? _events;

        public MockBetweenGamesScenePreparer(List<string>? events = null)
        {
            _events = events;
        }

        public bool Result { get; set; } = true;

        public int PrepareCount { get; private set; }

        public Task<bool> PrepareAsync(
            RiotId target,
            MatchSummary? lastGame,
            CancellationToken cancellationToken)
        {
            PrepareCount++;
            _events?.Add("prepare");
            return Task.FromResult(Result);
        }
    }

    private sealed class MockTwitchController : ITwitchController
    {
        public Task UpdateChannelMetadataAsync(string title, string? gameId, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<bool> IsLiveAsync(CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    private sealed class MockLeagueLauncher : ILeagueSpectatorLauncher
    {
        public int LaunchCount { get; private set; }

        public bool SessionRunning { get; set; } = true;

        public SpectatorSessionState SessionState { get; set; } = SpectatorSessionState.Running;

        public int StopCount { get; private set; }

        public Queue<bool> SessionRunningResults { get; } = new();

        public Task<StreamSession> LaunchAsync(
            ActiveGame activeGame,
            RiotId? target,
            string? targetPuuid,
            CancellationToken cancellationToken)
        {
            LaunchCount++;
            SessionRunning = true;
            SessionState = SpectatorSessionState.Running;
            return Task.FromResult(new StreamSession(Guid.NewGuid(), activeGame, DateTimeOffset.UnixEpoch, ProcessId: 100));
        }

        public bool IsSessionRunning(StreamSession session) =>
            SessionRunningResults.Count == 0
                ? SessionRunning && SessionState is not SpectatorSessionState.Exited
                : SessionRunningResults.Dequeue();

        public SpectatorSessionState GetSessionState(StreamSession session) =>
            SessionRunning
                ? SessionState
                : SpectatorSessionState.Exited;

        public Task StopSessionAsync(StreamSession session, CancellationToken cancellationToken)
        {
            StopCount++;
            SessionRunning = false;
            SessionState = SpectatorSessionState.Exited;
            return Task.CompletedTask;
        }
    }

    private sealed class MockWindowController : ISpectatorWindowController
    {
        public Task<bool> WaitForAndFocusAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task EnableDirectedCameraAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> FollowParticipantAsync(GameParticipant participant, RiotId? target, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class MockOverlayWriter : IOverlayStateWriter
    {
        public List<OverlayState> States { get; } = new();

        public Task WriteAsync(OverlayState state, CancellationToken cancellationToken)
        {
            States.Add(state);
            return Task.CompletedTask;
        }
    }

    private sealed class MockMatchRepository : IMatchRepository
    {
        public Task SaveAsync(MatchSummary summary, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<MatchSummary>> GetRecentAsync(RiotId riotId, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MatchSummary>>(Array.Empty<MatchSummary>());
    }

    private sealed class MockClock : ISystemClock
    {
        public MockClock(DateTimeOffset now)
        {
            Now = now;
        }

        public DateTimeOffset Now { get; }

        public List<TimeSpan> Delays { get; } = new();

        public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        }
    }
}
