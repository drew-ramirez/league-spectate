using System.Net;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;
using SpectateStreamBot.Infrastructure.Riot;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class RiotClientTests
{
    [Fact]
    public async Task ResolvePuuidAsync_ReadsPuuidFromAccountResponse()
    {
        const string envName = "RIOT_TEST_KEY";
        Environment.SetEnvironmentVariable(envName, "test-key");
        StubHandler handler = new(_ => Json(HttpStatusCode.OK, """{"puuid":"target-puuid"}"""));
        RiotAccountClient client = new(CreateRiotHttpClient(handler, envName), Options.Create(new RiotOptions { ApiKeyEnvironmentVariable = envName }));

        string puuid = await client.ResolvePuuidAsync(new RiotId("FriendName", "NA1"), CancellationToken.None);

        Assert.Equal("target-puuid", puuid);
        Assert.Equal("test-key", handler.LastRequest?.Headers.GetValues("X-Riot-Token").Single());
        Environment.SetEnvironmentVariable(envName, null);
    }

    [Fact]
    public async Task GetActiveGameAsync_ReturnsNullForNotFound()
    {
        const string envName = "RIOT_TEST_KEY";
        Environment.SetEnvironmentVariable(envName, "test-key");
        StubHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        RiotSpectatorClient client = CreateSpectatorClient(handler, envName);

        ActiveGame? activeGame = await client.GetActiveGameAsync("puuid", CancellationToken.None);

        Assert.Null(activeGame);
        Environment.SetEnvironmentVariable(envName, null);
    }

    [Fact]
    public async Task RiotHttpClient_ThrowsRateLimitedExceptionFor429()
    {
        const string envName = "RIOT_TEST_KEY";
        Environment.SetEnvironmentVariable(envName, "test-key");
        StubHandler handler = new(_ =>
        {
            HttpResponseMessage response = new(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return response;
        });
        RiotAccountClient client = new(CreateRiotHttpClient(handler, envName), Options.Create(new RiotOptions { ApiKeyEnvironmentVariable = envName }));

        RiotRateLimitedException ex = await Assert.ThrowsAsync<RiotRateLimitedException>(
            () => client.ResolvePuuidAsync(new RiotId("FriendName", "NA1"), CancellationToken.None));

        Assert.Equal(TimeSpan.FromSeconds(7), ex.RetryAfter);
        Environment.SetEnvironmentVariable(envName, null);
    }

    [Fact]
    public async Task GetActiveGameAsync_ThrowsForServerError()
    {
        const string envName = "RIOT_TEST_KEY";
        Environment.SetEnvironmentVariable(envName, "test-key");
        StubHandler handler = new(_ => Json(HttpStatusCode.InternalServerError, """{"status":"bad"}"""));
        RiotSpectatorClient client = CreateSpectatorClient(handler, envName);

        await Assert.ThrowsAsync<RiotApiException>(() => client.GetActiveGameAsync("puuid", CancellationToken.None));
        Environment.SetEnvironmentVariable(envName, null);
    }

    private static RiotSpectatorClient CreateSpectatorClient(StubHandler handler, string envName) =>
        new(
            CreateRiotHttpClient(handler, envName),
            Options.Create(new RiotOptions { ApiKeyEnvironmentVariable = envName, Platform = "na1" }),
            Options.Create(new LeagueOptions()));

    private static RiotHttpClient CreateRiotHttpClient(HttpMessageHandler handler, string envName) =>
        new(new HttpClient(handler), Options.Create(new RiotOptions { ApiKeyEnvironmentVariable = envName }));

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_handler(request));
        }
    }
}
