using System.Net;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Riot;

public sealed class RiotHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly RiotOptions _options;

    public RiotHttpClient(HttpClient httpClient, IOptions<RiotOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string requestUri, CancellationToken cancellationToken)
    {
        string? apiKey = Environment.GetEnvironmentVariable(_options.ApiKeyEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException($"Missing Riot API key environment variable '{_options.ApiKeyEnvironmentVariable}'.");
        }

        using HttpRequestMessage request = new(method, requestUri);
        request.Headers.Add("X-Riot-Token", apiKey);

        HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == (HttpStatusCode)429)
        {
            throw new RiotRateLimitedException(response.Headers.RetryAfter?.Delta);
        }

        return response;
    }
}
