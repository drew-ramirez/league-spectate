using Microsoft.Extensions.Options;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Twitch;

public sealed class TwitchHelixClient
{
    private readonly HttpClient _httpClient;
    private readonly TwitchOptions _options;

    public TwitchHelixClient(HttpClient httpClient, IOptions<TwitchOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        string? clientId = Environment.GetEnvironmentVariable(_options.ClientIdEnvironmentVariable);
        string? accessToken = Environment.GetEnvironmentVariable(_options.AccessTokenEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(accessToken))
        {
            throw new InvalidOperationException("Twitch metadata is enabled but Twitch client ID or access token is missing.");
        }

        HttpRequestMessage request = new(method, $"https://api.twitch.tv/helix/{path.TrimStart('/')}");
        request.Headers.Add("Client-Id", clientId);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        _httpClient.SendAsync(request, cancellationToken);
}
