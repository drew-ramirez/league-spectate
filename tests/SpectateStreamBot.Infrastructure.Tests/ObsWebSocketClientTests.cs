using System.Text.Json;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.Obs;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class ObsWebSocketClientTests
{
    [Fact]
    public async Task EnsureSceneExistsAsync_UsesGetSceneList()
    {
        MockObsWebSocketTransport transport = new();
        ObsWebSocketController controller = CreateController(transport);

        bool exists = await controller.EnsureSceneExistsAsync("InGame", CancellationToken.None);

        Assert.True(exists);
        Assert.Contains(transport.SentMessages, message => message.Contains("\"requestType\":\"GetSceneList\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SetSceneAsync_SendsCurrentProgramSceneRequest()
    {
        MockObsWebSocketTransport transport = new();
        ObsWebSocketController controller = CreateController(transport);

        await controller.SetSceneAsync("InGame", CancellationToken.None);

        Assert.Contains(transport.SentMessages, message => message.Contains("\"requestType\":\"SetCurrentProgramScene\"", StringComparison.Ordinal));
        Assert.Contains(transport.SentMessages, message => message.Contains("\"sceneName\":\"InGame\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SendRequestAsync_WithAuthentication_SendsIdentifyAuthentication()
    {
        const string envName = "OBS_TEST_PASSWORD";
        Environment.SetEnvironmentVariable(envName, "test-password");
        MockObsWebSocketTransport transport = new(includeAuthentication: true);
        ObsWebSocketClient client = new(
            new MockObsWebSocketTransportFactory(transport),
            Options.Create(new ObsOptions { PasswordEnvironmentVariable = envName }));

        await client.SendRequestAsync("StartStream", null, CancellationToken.None);

        using JsonDocument identify = JsonDocument.Parse(transport.SentMessages[0]);
        Assert.True(identify.RootElement.GetProperty("d").TryGetProperty("authentication", out JsonElement auth));
        Assert.False(string.IsNullOrWhiteSpace(auth.GetString()));

        Environment.SetEnvironmentVariable(envName, null);
    }

    private static ObsWebSocketController CreateController(MockObsWebSocketTransport transport)
    {
        ObsWebSocketClient client = new(
            new MockObsWebSocketTransportFactory(transport),
            Options.Create(new ObsOptions()));
        return new ObsWebSocketController(client);
    }

    private sealed class MockObsWebSocketTransportFactory : IObsWebSocketTransportFactory
    {
        private readonly MockObsWebSocketTransport _transport;

        public MockObsWebSocketTransportFactory(MockObsWebSocketTransport transport)
        {
            _transport = transport;
        }

        public IObsWebSocketTransport Create() => _transport;
    }

    private sealed class MockObsWebSocketTransport : IObsWebSocketTransport
    {
        private readonly bool _includeAuthentication;
        private int _receiveCount;

        public MockObsWebSocketTransport(bool includeAuthentication = false)
        {
            _includeAuthentication = includeAuthentication;
        }

        public List<string> SentMessages { get; } = new();

        public Task ConnectAsync(Uri uri, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendAsync(string message, CancellationToken cancellationToken)
        {
            SentMessages.Add(message);
            return Task.CompletedTask;
        }

        public Task<string> ReceiveAsync(CancellationToken cancellationToken)
        {
            _receiveCount++;
            if (_receiveCount == 1)
            {
                return Task.FromResult(_includeAuthentication
                    ? """{"op":0,"d":{"rpcVersion":1,"authentication":{"challenge":"challenge","salt":"salt"}}}"""
                    : """{"op":0,"d":{"rpcVersion":1}}""");
            }

            if (_receiveCount == 2)
            {
                return Task.FromResult("""{"op":2,"d":{"negotiatedRpcVersion":1}}""");
            }

            using JsonDocument request = JsonDocument.Parse(SentMessages[^1]);
            JsonElement data = request.RootElement.GetProperty("d");
            string requestType = data.GetProperty("requestType").GetString() ?? "";
            string requestId = data.GetProperty("requestId").GetString() ?? "";
            string responseData = requestType == "GetSceneList"
                ? ""","responseData":{"scenes":[{"sceneName":"Idle"},{"sceneName":"InGame"}]}"""
                : ""","responseData":{}""";

            return Task.FromResult(
                "{\"op\":7,\"d\":{\"requestType\":\"" + requestType
                + "\",\"requestId\":\"" + requestId
                + "\",\"requestStatus\":{\"result\":true,\"code\":100}"
                + responseData
                + "}}");
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
