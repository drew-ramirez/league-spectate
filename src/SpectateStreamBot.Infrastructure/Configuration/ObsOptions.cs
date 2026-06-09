namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class ObsOptions
{
    public string Host { get; init; } = "127.0.0.1";

    public int Port { get; init; } = 4455;

    public string PasswordEnvironmentVariable { get; init; } = "OBS_WS_PASSWORD";

    public string SceneIdle { get; init; } = "Idle";

    public string SceneLoading { get; init; } = "LoadingIntoGame";

    public string SceneInGame { get; init; } = "InGame";

    public string SceneBetweenGames { get; init; } = "BetweenGames";

    public string ScenePostGame { get; init; } = "PostGameSummary";

    public string SceneError { get; init; } = "ErrorUnavailable";
}
