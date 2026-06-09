using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;

namespace SpectateStreamBot.Infrastructure.Riot;

public sealed class RiotSpectatorClient : IRiotSpectatorClient
{
    private readonly RiotHttpClient _riotHttpClient;
    private readonly RiotOptions _options;
    private readonly LeagueOptions _leagueOptions;

    public RiotSpectatorClient(
        RiotHttpClient riotHttpClient,
        IOptions<RiotOptions> options,
        IOptions<LeagueOptions> leagueOptions)
    {
        _riotHttpClient = riotHttpClient;
        _options = options.Value;
        _leagueOptions = leagueOptions.Value;
    }

    public async Task<ActiveGame?> GetActiveGameAsync(string puuid, CancellationToken cancellationToken)
    {
        string encodedPuuid = Uri.EscapeDataString(puuid);
        string url = $"https://{_options.Platform}.api.riotgames.com/lol/spectator/v5/active-games/by-summoner/{encodedPuuid}";

        using HttpResponseMessage response = await _riotHttpClient.SendAsync(HttpMethod.Get, url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new RiotApiException(response.StatusCode, $"Spectator request failed: {(int)response.StatusCode} {body}");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        JsonElement root = document.RootElement;

        long gameStartMillis = TryGetLong(root, "gameStartTime");
        TimeSpan gameLength = TimeSpan.FromSeconds(root.TryGetProperty("gameLength", out JsonElement length) ? length.GetInt64() : 0);
        string platformId = root.TryGetProperty("platformId", out JsonElement platform)
            ? platform.GetString() ?? _options.Platform.ToUpperInvariant()
            : _options.Platform.ToUpperInvariant();
        string encryptionKey = root.TryGetProperty("observers", out JsonElement observers)
            ? TryGetString(observers, "encryptionKey") ?? ""
            : "";
        string spectatorHost = _leagueOptions.SpectatorHostOverride
            ?? SpectatorHostMap.GetHost(_options.Platform);

        List<GameParticipant> participants = new();
        int index = 0;
        if (root.TryGetProperty("participants", out JsonElement participantArray))
        {
            foreach (JsonElement participant in participantArray.EnumerateArray())
            {
                participants.Add(new GameParticipant(
                    TryGetString(participant, "puuid"),
                    TryGetString(participant, "summonerName"),
                    TryGetString(participant, "championName"),
                    TryGetInt(participant, "championId"),
                    TryGetInt(participant, "teamId"),
                    index++));
            }
        }

        return new ActiveGame(
            TryGetLong(root, "gameId"),
            platformId,
            TryGetLong(root, "gameQueueConfigId"),
            DateTimeOffset.FromUnixTimeMilliseconds(gameStartMillis),
            gameLength,
            spectatorHost,
            encryptionKey,
            participants);
    }

    private static string? TryGetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;

    private static int TryGetInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int result) ? result : 0;

    private static long TryGetLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.TryGetInt64(out long result) ? result : 0;
}
