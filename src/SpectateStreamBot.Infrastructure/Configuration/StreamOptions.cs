namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class StreamOptions
{
    public int IdleTimeoutSeconds { get; init; } = 3600;
}
