using System.Text.Json;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Riot;

public sealed class RiotMatchClient : IRiotMatchClient
{
    private readonly RiotHttpClient _riotHttpClient;
    private readonly RiotOptions _options;

    public RiotMatchClient(RiotHttpClient riotHttpClient, IOptions<RiotOptions> options)
    {
        _riotHttpClient = riotHttpClient;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<string>> GetRecentMatchIdsAsync(string puuid, int count, CancellationToken cancellationToken)
    {
        string url = $"https://{_options.MatchRegion}.api.riotgames.com/lol/match/v5/matches/by-puuid/{Uri.EscapeDataString(puuid)}/ids?start=0&count={count}";
        using HttpResponseMessage response = await _riotHttpClient.SendAsync(HttpMethod.Get, url, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        string[]? matchIds = await JsonSerializer.DeserializeAsync<string[]>(stream, cancellationToken: cancellationToken);
        return matchIds ?? Array.Empty<string>();
    }

    public async Task<MatchSummary?> GetMatchSummaryAsync(
        string matchId,
        RiotId riotId,
        string targetPuuid,
        CancellationToken cancellationToken)
    {
        string url = $"https://{_options.MatchRegion}.api.riotgames.com/lol/match/v5/matches/{Uri.EscapeDataString(matchId)}";
        using HttpResponseMessage response = await _riotHttpClient.SendAsync(HttpMethod.Get, url, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        JsonElement info = document.RootElement.GetProperty("info");

        foreach (JsonElement participant in info.GetProperty("participants").EnumerateArray())
        {
            if (!string.Equals(TryGetString(participant, "puuid"), targetPuuid, StringComparison.Ordinal))
            {
                continue;
            }

            int neutralMinions = TryGetInt(participant, "neutralMinionsKilled");
            int laneMinions = TryGetInt(participant, "totalMinionsKilled");
            TimeSpan duration = TimeSpan.FromSeconds(TryGetLong(info, "gameDuration"));
            DateTimeOffset endedAt = info.TryGetProperty("gameEndTimestamp", out JsonElement ended)
                ? DateTimeOffset.FromUnixTimeMilliseconds(ended.GetInt64())
                : DateTimeOffset.UtcNow;

            return new MatchSummary(
                matchId,
                riotId,
                TryGetBool(participant, "win"),
                TryGetString(participant, "championName") ?? "Unknown",
                TryGetInt(participant, "kills"),
                TryGetInt(participant, "deaths"),
                TryGetInt(participant, "assists"),
                laneMinions + neutralMinions,
                TryGetInt(participant, "totalDamageDealtToChampions"),
                TryGetInt(participant, "visionScore"),
                $"Queue {TryGetInt(info, "queueId")}",
                duration,
                endedAt);
        }

        return null;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new RiotApiException(response.StatusCode, $"Match request failed: {(int)response.StatusCode} {body}");
    }

    private static string? TryGetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;

    private static int TryGetInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int result) ? result : 0;

    private static long TryGetLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.TryGetInt64(out long result) ? result : 0;

    private static bool TryGetBool(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
}
