using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.Obs;

public sealed class ObsWebSocketClient
{
    private readonly IObsWebSocketTransportFactory _transportFactory;
    private readonly ObsOptions _options;

    public ObsWebSocketClient(
        IObsWebSocketTransportFactory transportFactory,
        IOptions<ObsOptions> options)
    {
        _transportFactory = transportFactory;
        _options = options.Value;
    }

    public async Task<JsonElement?> SendRequestAsync(
        string requestType,
        JsonObject? requestData,
        CancellationToken cancellationToken)
    {
        try
        {
            await using IObsWebSocketTransport transport = _transportFactory.Create();
            await transport.ConnectAsync(new Uri($"ws://{_options.Host}:{_options.Port}"), cancellationToken);
            await IdentifyAsync(transport, cancellationToken);

            string requestId = Guid.NewGuid().ToString("N");
            JsonObject request = new()
            {
                ["op"] = 6,
                ["d"] = new JsonObject
                {
                    ["requestType"] = requestType,
                    ["requestId"] = requestId,
                    ["requestData"] = requestData ?? new JsonObject()
                }
            };
            await transport.SendAsync(request.ToJsonString(), cancellationToken);

            while (true)
            {
                using JsonDocument document = JsonDocument.Parse(await transport.ReceiveAsync(cancellationToken));
                JsonElement root = document.RootElement;
                int op = root.GetProperty("op").GetInt32();
                if (op != 7)
                {
                    continue;
                }

                JsonElement data = root.GetProperty("d");
                if (!string.Equals(data.GetProperty("requestId").GetString(), requestId, StringComparison.Ordinal))
                {
                    continue;
                }

                JsonElement status = data.GetProperty("requestStatus");
                if (!status.GetProperty("result").GetBoolean())
                {
                    int code = status.TryGetProperty("code", out JsonElement codeElement) ? codeElement.GetInt32() : 0;
                    string comment = status.TryGetProperty("comment", out JsonElement commentElement)
                        ? commentElement.GetString() ?? "OBS request failed."
                        : "OBS request failed.";
                    throw new ObsWebSocketException($"{requestType} failed with OBS status {code}: {comment}");
                }

                if (!data.TryGetProperty("responseData", out JsonElement responseData))
                {
                    return null;
                }

                return responseData.Clone();
            }
        }
        catch (Exception ex) when (ex is not ObsWebSocketException and not OperationCanceledException)
        {
            throw new ObsWebSocketException($"Unable to communicate with OBS WebSocket at {_options.Host}:{_options.Port}.", ex);
        }
    }

    private async Task IdentifyAsync(IObsWebSocketTransport transport, CancellationToken cancellationToken)
    {
        using JsonDocument hello = JsonDocument.Parse(await transport.ReceiveAsync(cancellationToken));
        JsonElement root = hello.RootElement;
        if (root.GetProperty("op").GetInt32() != 0)
        {
            throw new ObsWebSocketException("OBS did not send a Hello message.");
        }

        JsonElement data = root.GetProperty("d");
        int rpcVersion = data.TryGetProperty("rpcVersion", out JsonElement rpc)
            ? rpc.GetInt32()
            : 1;

        JsonObject identifyData = new()
        {
            ["rpcVersion"] = rpcVersion,
            ["eventSubscriptions"] = 0
        };

        if (data.TryGetProperty("authentication", out JsonElement authentication))
        {
            string? password = Environment.GetEnvironmentVariable(_options.PasswordEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new ObsWebSocketException($"OBS authentication is required but '{_options.PasswordEnvironmentVariable}' is not set.");
            }

            string challenge = authentication.GetProperty("challenge").GetString() ?? "";
            string salt = authentication.GetProperty("salt").GetString() ?? "";
            identifyData["authentication"] = CreateAuthentication(password, salt, challenge);
        }

        JsonObject identify = new()
        {
            ["op"] = 1,
            ["d"] = identifyData
        };
        await transport.SendAsync(identify.ToJsonString(), cancellationToken);

        using JsonDocument identified = JsonDocument.Parse(await transport.ReceiveAsync(cancellationToken));
        if (identified.RootElement.GetProperty("op").GetInt32() != 2)
        {
            throw new ObsWebSocketException("OBS did not accept Identify.");
        }
    }

    private static string CreateAuthentication(string password, string salt, string challenge)
    {
        string secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
    }
}
