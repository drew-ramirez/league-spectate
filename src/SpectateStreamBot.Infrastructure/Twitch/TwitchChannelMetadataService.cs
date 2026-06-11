using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Twitch;

public sealed class TwitchChannelMetadataService : ITwitchController
{
    private readonly TwitchHelixClient _client;
    private readonly TwitchOptions _options;

    public TwitchChannelMetadataService(TwitchHelixClient client, IOptions<TwitchOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task UpdateChannelMetadataAsync(string title, string? gameId, CancellationToken cancellationToken)
    {
        if (!_options.Enabled || !_options.UpdateChannelTitle)
        {
            return;
        }

        using HttpRequestMessage request = _client.CreateRequest(HttpMethod.Patch, $"channels?broadcaster_id={Uri.EscapeDataString(_options.BroadcasterId)}");
        request.Content = JsonContent.Create(new
        {
            title,
            game_id = gameId
        });

        using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<bool> IsLiveAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return false;
        }

        using HttpRequestMessage request = _client.CreateRequest(HttpMethod.Get, $"streams?user_id={Uri.EscapeDataString(_options.BroadcasterId)}");
        using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return body.Contains("\"data\":[{", StringComparison.Ordinal);
    }
}
