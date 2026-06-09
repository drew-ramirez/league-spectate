using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Riot;

public sealed class RiotAccountClient : IRiotAccountClient
{
    private readonly RiotHttpClient _riotHttpClient;
    private readonly RiotOptions _options;

    public RiotAccountClient(RiotHttpClient riotHttpClient, IOptions<RiotOptions> options)
    {
        _riotHttpClient = riotHttpClient;
        _options = options.Value;
    }

    public async Task<string> ResolvePuuidAsync(RiotId riotId, CancellationToken cancellationToken)
    {
        string gameName = Uri.EscapeDataString(riotId.GameName);
        string tagLine = Uri.EscapeDataString(riotId.TagLine);
        string url = $"https://{_options.AccountRegion}.api.riotgames.com/riot/account/v1/accounts/by-riot-id/{gameName}/{tagLine}";

        using HttpResponseMessage response = await _riotHttpClient.SendAsync(HttpMethod.Get, url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new RiotApiException(response.StatusCode, $"Riot ID '{riotId}' was not found.");
        }

        await EnsureSuccessAsync(response, cancellationToken);

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.GetProperty("puuid").GetString()
            ?? throw new RiotApiException(response.StatusCode, "Account response did not include a PUUID.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new RiotApiException(response.StatusCode, $"Riot API request failed: {(int)response.StatusCode} {body}");
    }
}
