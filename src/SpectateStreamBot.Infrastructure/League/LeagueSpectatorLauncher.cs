using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;

namespace SpectateStreamBot.Infrastructure.League;

public sealed class LeagueSpectatorLauncher : ILeagueSpectatorLauncher
{
    private static readonly string[] R3dGameFinishedMarkers =
    [
        "Received Game End Packet",
        "Finished Main Loop",
        "Exiting Application"
    ];

    private static readonly string[] R3dGameFailedMarkers =
    [
        "Replay download failed",
        "download disabled due to errors fetching data chunks"
    ];

    private readonly SpectatorCommandBuilder _commandBuilder;
    private readonly ILogger<LeagueSpectatorLauncher> _logger;

    public LeagueSpectatorLauncher(
        SpectatorCommandBuilder commandBuilder,
        ILogger<LeagueSpectatorLauncher> logger)
    {
        _commandBuilder = commandBuilder;
        _logger = logger;
    }

    public async Task<StreamSession> LaunchAsync(
        ActiveGame activeGame,
        RiotId? target,
        string? targetPuuid,
        CancellationToken cancellationToken)
    {
        SpectatorCommand command = _commandBuilder.Build(activeGame);
        _logger.LogInformation(
            "Launching League spectator. FileName={FileName}; Arguments={Arguments}",
            command.FileName,
            RedactLaunchSecrets(string.Join(" | ", command.Arguments), activeGame, targetPuuid));

        using Process process = await TryStartThroughLeagueClientApiAsync(activeGame, target, targetPuuid, command, cancellationToken)
            ?? StartProcess(command);

        _logger.LogInformation("League spectator process is ready with PID {ProcessId}.", process.Id);
        await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
        if (process.HasExited)
        {
            throw new InvalidOperationException($"League spectator process exited immediately with code {process.ExitCode}.");
        }

        StreamSession session = new(Guid.NewGuid(), activeGame, DateTimeOffset.UtcNow, ProcessId: process.Id);
        return session;
    }

    public bool IsSessionRunning(StreamSession session)
    {
        using Process? process = TryGetSessionProcess(session);
        return process is not null && !process.HasExited;
    }

    public SpectatorSessionState GetSessionState(StreamSession session)
    {
        using Process? process = TryGetSessionProcess(session);
        if (process is null || process.HasExited)
        {
            return SpectatorSessionState.Exited;
        }

        SpectatorCommand command = _commandBuilder.Build(session.ActiveGame);
        if (LatestR3dLogShowsGameFailed(command.FileName, session.ActiveGame.GameId))
        {
            return SpectatorSessionState.Failed;
        }

        return LatestR3dLogShowsGameFinished(command.FileName, session.ActiveGame.GameId)
            ? SpectatorSessionState.Finished
            : SpectatorSessionState.Running;
    }

    public async Task StopSessionAsync(StreamSession session, CancellationToken cancellationToken)
    {
        using Process? process = TryGetSessionProcess(session);
        if (process is null || process.HasExited)
        {
            return;
        }

        _logger.LogInformation("Stopping League spectator process PID {ProcessId}.", process.Id);
        await StopProcessAsync(process, session.ProcessId, cancellationToken);
    }

    private async Task StopProcessAsync(
        Process process,
        int? loggedProcessId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (process.CloseMainWindow())
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                    if (process.HasExited)
                    {
                        return;
                    }
                }
            }

            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception ex)
        {
            _logger.LogWarning(ex, "Failed to stop League spectator process PID {ProcessId}.", loggedProcessId);
        }
    }

    private static Process? TryGetSessionProcess(StreamSession session)
    {
        if (session.ProcessId is null)
        {
            return null;
        }

        try
        {
            return Process.GetProcessById(session.ProcessId.Value);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    private Process StartProcess(SpectatorCommand command)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = command.FileName,
            WorkingDirectory = Path.GetDirectoryName(command.FileName),
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string argument in command.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            return Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to launch League spectator process.");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            _logger.LogWarning(ex, "Direct League spectator launch was denied. Retrying through Windows shell.");
        }

        ProcessStartInfo shellStartInfo = new()
        {
            FileName = command.FileName,
            WorkingDirectory = Path.GetDirectoryName(command.FileName),
            UseShellExecute = true,
            Arguments = BuildArgumentString(command.Arguments)
        };

        return Process.Start(shellStartInfo)
            ?? throw new InvalidOperationException("Failed to launch League spectator process through Windows shell.");
    }

    private async Task<Process?> TryStartThroughLeagueClientApiAsync(
        ActiveGame activeGame,
        RiotId? target,
        string? targetPuuid,
        SpectatorCommand command,
        CancellationToken cancellationToken)
    {
        string? lockfilePath = GetLeagueClientLockfilePath(command.FileName);
        if (lockfilePath is null || !File.Exists(lockfilePath))
        {
            return null;
        }

        LeagueClientLockfile? lockfile = TryReadLeagueClientLockfile(lockfilePath);
        if (lockfile is null)
        {
            return null;
        }

        string? participantPuuid = string.IsNullOrWhiteSpace(targetPuuid)
            ? activeGame.Participants
            .FirstOrDefault(participant => !string.IsNullOrWhiteSpace(participant.Puuid))
            ?.Puuid
            : targetPuuid;

        using HttpClientHandler handler = new()
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        using HttpClient client = new(handler)
        {
            BaseAddress = new Uri($"{lockfile.Protocol}://127.0.0.1:{lockfile.Port}")
        };
        string credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"riot:{lockfile.Password}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        await EnsureLeagueClientLoggedInAsync(client, cancellationToken);
        await StopFinishedExistingWatchAsync(client, command.FileName, activeGame.GameId, cancellationToken);
        HashSet<int> existingGameProcessIds = Process.GetProcessesByName("League of Legends")
            .Select(process => process.Id)
            .ToHashSet();

        string? leagueClientPuuid = await TryResolveLeagueClientPuuidAsync(client, target, cancellationToken);
        string? launchPuuid = leagueClientPuuid ?? participantPuuid;
        if (!string.IsNullOrWhiteSpace(leagueClientPuuid))
        {
            _logger.LogInformation("Resolved target through League Client for spectator launch.");
        }

        object spectateGameInfo = new
        {
            dropInSpectateGameId = activeGame.GameId.ToString(),
            gameQueueType = GetQueueType(activeGame.GameQueueConfigId),
            allowObserveMode = "ALL",
            puuid = launchPuuid ?? "",
            spectatorKey = activeGame.EncryptionKey
        };

        (string Path, object Body)[] requests =
        [
            ("/lol-gameflow/v2/spectate/launch", spectateGameInfo),
            ("/lol-gameflow/v2/spectate/launch", new { args = spectateGameInfo }),
            ("/lol-spectator/v1/spectate/launch", spectateGameInfo),
            ("/lol-spectator/v1/spectate/launch", new { spectateGameInfo })
        ];

        List<string> launchErrors = new();
        foreach (string targetName in GetClientSpectateTargetNames(target))
        {
            LaunchAttemptResult result = await PostJsonAsync(
                client,
                "/lol-gameflow/v1/spectate/launch",
                targetName,
                cancellationToken);
            if (result.IsSuccess)
            {
                _logger.LogInformation("League Client API accepted spectator launch at /lol-gameflow/v1/spectate/launch.");
                return await WaitForProperSpectateProcessAsync(
                    existingGameProcessIds,
                    client,
                    activeGame.GameId,
                    cancellationToken);
            }

            Process? existingProcess = await TryAdoptAlreadyRunningWatchAsync(
                client,
                activeGame.GameId,
                command,
                result,
                cancellationToken);
            if (existingProcess is not null)
            {
                return existingProcess;
            }

            launchErrors.Add(FormatLaunchError(
                "/lol-gameflow/v1/spectate/launch",
                result,
                activeGame,
                launchPuuid));
            _logger.LogWarning(
                "League Client API spectator launch failed at {Path}: {StatusCode} {ResponseBody}",
                "/lol-gameflow/v1/spectate/launch",
                result.StatusCode,
                RedactLaunchSecrets(result.ResponseBody, activeGame, launchPuuid));
        }

        foreach ((string path, object body) in requests)
        {
            LaunchAttemptResult result = await PostJsonAsync(client, path, body, cancellationToken);
            if (result.IsSuccess)
            {
                _logger.LogInformation("League Client API accepted spectator launch at {Path}.", path);
                return await WaitForProperSpectateProcessAsync(
                    existingGameProcessIds,
                    client,
                    activeGame.GameId,
                    cancellationToken);
            }

            Process? existingProcess = await TryAdoptAlreadyRunningWatchAsync(
                client,
                activeGame.GameId,
                command,
                result,
                cancellationToken);
            if (existingProcess is not null)
            {
                return existingProcess;
            }

            launchErrors.Add(FormatLaunchError(path, result, activeGame, launchPuuid));
            _logger.LogWarning(
                "League Client API spectator launch failed at {Path}: {StatusCode} {ResponseBody}",
                path,
                result.StatusCode,
                RedactLaunchSecrets(result.ResponseBody, activeGame, launchPuuid));
        }

        LaunchAttemptResult watchResult = await PostJsonAsync(
            client,
            "/lol-gameflow/v1/watch/launch",
            command.Arguments,
            cancellationToken);
        if (watchResult.IsSuccess)
        {
            _logger.LogInformation(
                "League Client API accepted terminal-style spectator launch at /lol-gameflow/v1/watch/launch.");
            return await WaitForWatchSpectateProcessAsync(existingGameProcessIds, client, cancellationToken);
        }

        Process? alreadyRunningProcess = await TryAdoptAlreadyRunningWatchAsync(
            client,
            activeGame.GameId,
            command,
            watchResult,
            cancellationToken);
        if (alreadyRunningProcess is not null)
        {
            return alreadyRunningProcess;
        }

        launchErrors.Add(FormatLaunchError(
            "/lol-gameflow/v1/watch/launch",
            watchResult,
            activeGame,
            launchPuuid));
        _logger.LogWarning(
            "League Client API spectator launch failed at {Path}: {StatusCode} {ResponseBody}",
            "/lol-gameflow/v1/watch/launch",
            watchResult.StatusCode,
            RedactLaunchSecrets(watchResult.ResponseBody, activeGame, launchPuuid));

        throw new InvalidOperationException(
            "League Client API did not accept a proper spectator launch. "
            + "The terminal-style watch launch also failed. "
            + $"Last errors: {string.Join(" | ", launchErrors.TakeLast(4))}");
    }

    private async Task<Process?> TryAdoptAlreadyRunningWatchAsync(
        HttpClient client,
        long expectedGameId,
        SpectatorCommand command,
        LaunchAttemptResult result,
        CancellationToken cancellationToken)
    {
        if (!IsAlreadyRunningWatchError(result))
        {
            return null;
        }

        Process? process = await TryGetExistingSpectateProcessAsync(
            client,
            expectedGameId,
            command.FileName,
            cancellationToken);
        if (process is null)
        {
            return null;
        }

        _logger.LogInformation(
            "League Client reports a watch is already running; adopting existing spectator process PID {ProcessId}.",
            process.Id);
        return process;
    }

    private async Task StopFinishedExistingWatchAsync(
        HttpClient client,
        string executablePath,
        long nextGameId,
        CancellationToken cancellationToken)
    {
        string? watch = await TryGetJsonStringAsync(client, "/lol-gameflow/v1/watch", cancellationToken);
        if (string.IsNullOrWhiteSpace(watch)
            || !LatestR3dLogShowsAnyTerminalState(executablePath))
        {
            return;
        }

        Process? process = Process.GetProcessesByName("League of Legends")
            .Where(value => !value.HasExited)
            .OrderByDescending(value => value.StartTime)
            .FirstOrDefault();
        if (process is null)
        {
            return;
        }

        _logger.LogInformation(
            "Stopping finished existing League spectator process PID {ProcessId} before launching game {GameId}.",
            process.Id,
            nextGameId);
        using (process)
        {
            await StopProcessAsync(process, process.Id, cancellationToken);
        }
    }

    private static async Task<string?> TryResolveLeagueClientPuuidAsync(
        HttpClient client,
        RiotId? target,
        CancellationToken cancellationToken)
    {
        if (target is null
            || string.IsNullOrWhiteSpace(target.GameName)
            || string.IsNullOrWhiteSpace(target.TagLine))
        {
            return null;
        }

        object[] aliases =
        [
            new
            {
                gameName = target.GameName,
                tagLine = target.TagLine
            }
        ];

        using StringContent content = new(
            JsonSerializer.Serialize(aliases),
            Encoding.UTF8,
            "application/json");
        using HttpResponseMessage response = await client.PostAsync(
            "/lol-summoner/v1/summoners/aliases",
            content,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        using JsonDocument document = JsonDocument.Parse(responseBody);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
        {
            return null;
        }

        JsonElement first = root[0];
        return first.TryGetProperty("puuid", out JsonElement puuid)
            ? puuid.GetString()
            : null;
    }

    private static IEnumerable<string> GetClientSpectateTargetNames(RiotId? target)
    {
        if (target is null || string.IsNullOrWhiteSpace(target.GameName))
        {
            yield break;
        }

        yield return target.GameName;

        if (!string.IsNullOrWhiteSpace(target.TagLine))
        {
            yield return target.ToString();
        }
    }

    private static async Task<LaunchAttemptResult> PostJsonAsync(
        HttpClient client,
        string path,
        object body,
        CancellationToken cancellationToken)
    {
        using StringContent content = new(
            JsonSerializer.Serialize(body),
            Encoding.UTF8,
            "application/json");
        using HttpResponseMessage response = await client.PostAsync(path, content, cancellationToken);
        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        return new LaunchAttemptResult(response.IsSuccessStatusCode, (int)response.StatusCode, responseBody);
    }

    private static string FormatLaunchError(
        string path,
        LaunchAttemptResult result,
        ActiveGame activeGame,
        string? participantPuuid) =>
        $"{path}: {result.StatusCode} {RedactLaunchSecrets(result.ResponseBody, activeGame, participantPuuid)}";

    private async Task EnsureLeagueClientLoggedInAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await client.GetAsync("/lol-login/v1/session", cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new InvalidOperationException(
            "League Client is running but is not logged in. Log into the League Client before starting a spectator launch. "
            + $"LCU login session response: {(int)response.StatusCode} {responseBody}");
    }

    private static async Task<Process> WaitForProperSpectateProcessAsync(
        HashSet<int> existingGameProcessIds,
        HttpClient client,
        long expectedGameId,
        CancellationToken cancellationToken)
    {
        Process? process = null;
        string? lastPhase = null;
        bool? lastSpectate = null;
        string? lastWatch = null;
        long? lastSessionGameId = null;

        for (int attempt = 0; attempt < 80; attempt++)
        {
            process ??= Process.GetProcessesByName("League of Legends")
                .Where(value => !existingGameProcessIds.Contains(value.Id))
                .OrderByDescending(value => value.StartTime)
                .FirstOrDefault();

            lastPhase = await TryGetJsonStringAsync(client, "/lol-gameflow/v1/gameflow-phase", cancellationToken);
            lastSpectate = await TryGetJsonBoolAsync(client, "/lol-gameflow/v1/spectate", cancellationToken);
            lastWatch = await TryGetJsonStringAsync(client, "/lol-gameflow/v1/watch", cancellationToken);
            lastSessionGameId = await TryGetSessionGameIdAsync(client, cancellationToken);

            if (process is not null
                && string.Equals(lastPhase, "InProgress", StringComparison.Ordinal)
                && lastSpectate == true
                && (lastSessionGameId is null || lastSessionGameId == expectedGameId))
            {
                return process;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        throw new InvalidOperationException(
            "League Client API accepted spectator launch, but no proper spectator session appeared. "
            + $"ProcessStarted={process is not null}; Phase={lastPhase ?? "<unknown>"}; "
            + $"Spectate={lastSpectate?.ToString() ?? "<unknown>"}; Watch={lastWatch ?? "<unknown>"}; "
            + $"SessionGameId={lastSessionGameId?.ToString() ?? "<unknown>"}.");
    }

    private static async Task<Process> WaitForWatchSpectateProcessAsync(
        HashSet<int> existingGameProcessIds,
        HttpClient client,
        CancellationToken cancellationToken)
    {
        Process? process = null;
        string? lastWatch = null;

        for (int attempt = 0; attempt < 80; attempt++)
        {
            process ??= Process.GetProcessesByName("League of Legends")
                .Where(value => !existingGameProcessIds.Contains(value.Id))
                .OrderByDescending(value => value.StartTime)
                .FirstOrDefault();
            lastWatch = await TryGetJsonStringAsync(client, "/lol-gameflow/v1/watch", cancellationToken);

            if (process is not null && !process.HasExited)
            {
                return process;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        throw new InvalidOperationException(
            "League Client API accepted terminal-style spectator launch, but no League game process appeared. "
            + $"Watch={lastWatch ?? "<unknown>"}.");
    }

    private static async Task<Process?> TryGetExistingSpectateProcessAsync(
        HttpClient client,
        long expectedGameId,
        string executablePath,
        CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            string? phase = await TryGetJsonStringAsync(client, "/lol-gameflow/v1/gameflow-phase", cancellationToken);
            bool? spectate = await TryGetJsonBoolAsync(client, "/lol-gameflow/v1/spectate", cancellationToken);
            string? watch = await TryGetJsonStringAsync(client, "/lol-gameflow/v1/watch", cancellationToken);
            long? sessionGameId = await TryGetSessionGameIdAsync(client, cancellationToken);

            bool sessionMatches = sessionGameId == expectedGameId
                || (sessionGameId is null && LatestR3dLogMatchesGame(executablePath, expectedGameId));
            bool spectating = spectate == true || !string.IsNullOrWhiteSpace(watch);
            if (spectating
                && sessionMatches
                && (string.Equals(phase, "InProgress", StringComparison.Ordinal)
                    || string.Equals(watch, "WatchInProgress", StringComparison.Ordinal)))
            {
                return Process.GetProcessesByName("League of Legends")
                    .Where(process => !process.HasExited)
                    .OrderByDescending(process => process.StartTime)
                    .FirstOrDefault();
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        return null;
    }

    private static bool LatestR3dLogMatchesGame(string executablePath, long expectedGameId)
    {
        FileInfo? logFile = TryGetLatestR3dLog(executablePath);
        return logFile is not null && R3dLogHasGameId(logFile, expectedGameId);
    }

    private static bool LatestR3dLogShowsGameFinished(string executablePath, long expectedGameId)
    {
        FileInfo? logFile = TryGetLatestR3dLog(executablePath);
        if (logFile is null)
        {
            return false;
        }

        bool gameIdMatched = false;
        bool gameFinished = false;
        string gameStartMarker = $"GameStartData::GameID={expectedGameId}";
        string sessionMarker = $"GameID({expectedGameId})";
        using FileStream stream = new(
            logFile.FullName,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Contains(gameStartMarker, StringComparison.Ordinal)
                || line.Contains(sessionMarker, StringComparison.Ordinal))
            {
                gameIdMatched = true;
            }

            if (R3dGameFinishedMarkers.Any(marker => line.Contains(marker, StringComparison.Ordinal)))
            {
                gameFinished = true;
            }
        }

        return gameIdMatched && gameFinished;
    }

    private static bool LatestR3dLogShowsGameFailed(string executablePath, long expectedGameId)
    {
        FileInfo? logFile = TryGetLatestR3dLog(executablePath);
        if (logFile is null)
        {
            return false;
        }

        bool gameIdMatched = false;
        bool gameFailed = false;
        string gameStartMarker = $"GameStartData::GameID={expectedGameId}";
        string sessionMarker = $"GameID({expectedGameId})";
        using FileStream stream = new(
            logFile.FullName,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Contains(gameStartMarker, StringComparison.Ordinal)
                || line.Contains(sessionMarker, StringComparison.Ordinal))
            {
                gameIdMatched = true;
            }

            if (R3dGameFailedMarkers.Any(marker => line.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            {
                gameFailed = true;
            }
        }

        return gameIdMatched && gameFailed;
    }

    private static bool LatestR3dLogShowsAnyTerminalState(string executablePath)
    {
        FileInfo? logFile = TryGetLatestR3dLog(executablePath);
        if (logFile is null)
        {
            return false;
        }

        using FileStream stream = new(
            logFile.FullName,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        while (reader.ReadLine() is { } line)
        {
            if (R3dGameFinishedMarkers.Any(marker => line.Contains(marker, StringComparison.Ordinal))
                || R3dGameFailedMarkers.Any(marker => line.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool R3dLogHasGameId(FileInfo logFile, long expectedGameId)
    {
        string gameStartMarker = $"GameStartData::GameID={expectedGameId}";
        string sessionMarker = $"GameID({expectedGameId})";
        using FileStream stream = new(
            logFile.FullName,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Contains(gameStartMarker, StringComparison.Ordinal)
                || line.Contains(sessionMarker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static FileInfo? TryGetLatestR3dLog(string executablePath)
    {
        string? gameDirectory = Path.GetDirectoryName(executablePath);
        if (gameDirectory is null)
        {
            return null;
        }

        DirectoryInfo? installDirectory = Directory.GetParent(gameDirectory);
        if (installDirectory is null)
        {
            return null;
        }

        string gameLogsDirectory = Path.Combine(installDirectory.FullName, "Logs", "GameLogs");
        if (!Directory.Exists(gameLogsDirectory))
        {
            return null;
        }

        return new DirectoryInfo(gameLogsDirectory)
            .EnumerateDirectories()
            .OrderByDescending(directory => directory.LastWriteTimeUtc)
            .Take(1)
            .SelectMany(directory => directory.EnumerateFiles("*r3dlog.txt"))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static bool IsAlreadyRunningWatchError(LaunchAttemptResult result) =>
        result.StatusCode is 400 or 403
        && result.ResponseBody.Contains("watch is already running", StringComparison.OrdinalIgnoreCase);

    private static async Task<string?> TryGetJsonStringAsync(
        HttpClient client,
        string path,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await client.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            using JsonDocument document = JsonDocument.Parse(responseBody);
            return document.RootElement.ValueKind == JsonValueKind.String
                ? document.RootElement.GetString()
                : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static async Task<bool?> TryGetJsonBoolAsync(
        HttpClient client,
        string path,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await client.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            using JsonDocument document = JsonDocument.Parse(responseBody);
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static async Task<long?> TryGetSessionGameIdAsync(HttpClient client, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await client.GetAsync("/lol-gameflow/v1/session", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            using JsonDocument document = JsonDocument.Parse(responseBody);
            return document.RootElement.TryGetProperty("gameData", out JsonElement gameData)
                && gameData.TryGetProperty("gameId", out JsonElement gameId)
                && gameId.TryGetInt64(out long result)
                    ? result
                    : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static string? GetLeagueClientLockfilePath(string executablePath)
    {
        string? gameDirectory = Path.GetDirectoryName(executablePath);
        if (gameDirectory is null)
        {
            return null;
        }

        DirectoryInfo? installDirectory = Directory.GetParent(gameDirectory);
        return installDirectory is null ? null : Path.Combine(installDirectory.FullName, "lockfile");
    }

    private static LeagueClientLockfile? TryReadLeagueClientLockfile(string path)
    {
        using FileStream stream = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream, Encoding.UTF8);
        string[] parts = reader.ReadToEnd().Trim().Split(':');
        if (parts.Length < 5 || !int.TryParse(parts[2], out int port))
        {
            return null;
        }

        return new LeagueClientLockfile(port, parts[3], parts[4]);
    }

    private static string GetQueueType(long queueId) => queueId switch
    {
        400 => "NORMAL",
        420 => "RANKED_SOLO_5x5",
        430 => "NORMAL",
        440 => "RANKED_FLEX_SR",
        450 => "ARAM",
        _ => ""
    };

    private static string RedactLaunchSecrets(string value, ActiveGame activeGame, string? participantPuuid)
    {
        string redacted = value.Replace(activeGame.EncryptionKey, "[spectator-key]", StringComparison.Ordinal);
        return string.IsNullOrWhiteSpace(participantPuuid)
            ? redacted
            : redacted.Replace(participantPuuid, "[participant-puuid]", StringComparison.Ordinal);
    }

    private static string BuildArgumentString(IReadOnlyList<string> arguments) =>
        string.Join(" ", arguments.Select(QuoteArgument));

    private static string QuoteArgument(string argument)
    {
        if (argument.Length == 0)
        {
            return "\"\"";
        }

        if (!argument.Any(char.IsWhiteSpace) && !argument.Contains('"'))
        {
            return argument;
        }

        StringBuilder builder = new();
        builder.Append('"');
        int backslashes = 0;
        foreach (char character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            if (character == '"')
            {
                builder.Append('\\', backslashes * 2 + 1);
                builder.Append(character);
                backslashes = 0;
                continue;
            }

            builder.Append('\\', backslashes);
            backslashes = 0;
            builder.Append(character);
        }

        builder.Append('\\', backslashes * 2);
        builder.Append('"');
        return builder.ToString();
    }

    private sealed record LeagueClientLockfile(int Port, string Password, string Protocol);

    private sealed record LaunchAttemptResult(bool IsSuccess, int StatusCode, string ResponseBody);
}
