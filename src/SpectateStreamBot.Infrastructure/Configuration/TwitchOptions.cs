namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class TwitchOptions
{
    public bool Enabled { get; init; }

    public string ClientIdEnvironmentVariable { get; init; } = "TWITCH_CLIENT_ID";

    public string AccessTokenEnvironmentVariable { get; init; } = "TWITCH_ACCESS_TOKEN";

    public string BroadcasterId { get; init; } = "";

    public bool UpdateChannelTitle { get; init; } = true;

    public string LiveTitleTemplate { get; init; } = "Spectating {RiotId} - {Champion} {QueueName}";

    public string IdleTitleTemplate { get; init; } = "Waiting for {RiotId}'s next game";

    public string LeagueGameId { get; init; } = "";
}
