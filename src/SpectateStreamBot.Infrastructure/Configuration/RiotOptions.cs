namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class RiotOptions
{
    public string ApiKeyEnvironmentVariable { get; init; } = "RIOT_API_KEY";

    public string GameName { get; init; } = "";

    public string TagLine { get; init; } = "";

    public string AccountRegion { get; init; } = "americas";

    public string Platform { get; init; } = "na1";

    public string MatchRegion { get; init; } = "americas";

    public int PollSeconds { get; init; } = 20;
}
