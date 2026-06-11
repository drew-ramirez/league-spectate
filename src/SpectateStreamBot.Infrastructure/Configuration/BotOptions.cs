namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class BotOptions
{
    public RiotOptions Riot { get; init; } = new();

    public LeagueOptions League { get; init; } = new();

    public ObsOptions Obs { get; init; } = new();

    public TwitchOptions Twitch { get; init; } = new();

    public OverlayOptions Overlay { get; init; } = new();

    public PorofessorOptions Porofessor { get; init; } = new();

    public StreamOptions Stream { get; init; } = new();

    public StorageOptions Storage { get; init; } = new();
}
