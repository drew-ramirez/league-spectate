namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class OverlayOptions
{
    public string Host { get; init; } = "127.0.0.1";

    public int Port { get; init; } = 7331;

    public string StateFile { get; init; } = "overlay_state.json";
}
