namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class LeagueOptions
{
    public string ExecutablePath { get; init; } = "C:/Riot Games/League of Legends/Game/League of Legends.exe";

    public string SpectatorCommandTemplate { get; init; } =
        "\"{ExecutablePath}\" \"spectator {SpectatorHost} {EncryptionKey} {GameId} {PlatformId}\" \"-UseRads\"";

    public string[] SpectatorArguments { get; init; } = [];

    public bool PreferDirectedCamera { get; init; } = true;

    public bool TargetFollowEnabled { get; init; } = true;

    public string? SpectatorHostOverride { get; init; }
}
