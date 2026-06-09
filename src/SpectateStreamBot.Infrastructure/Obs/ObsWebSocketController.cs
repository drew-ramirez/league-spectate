using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpectateStreamBot.Infrastructure.Obs;

public sealed class ObsWebSocketController : IObsController
{
    private readonly ObsWebSocketClient _client;

    public ObsWebSocketController(ObsWebSocketClient client)
    {
        _client = client;
    }

    public Task SetSceneAsync(string sceneName, CancellationToken cancellationToken) =>
        _client.SendRequestAsync(
            "SetCurrentProgramScene",
            new JsonObject { ["sceneName"] = sceneName },
            cancellationToken);

    public Task StartStreamAsync(CancellationToken cancellationToken) =>
        _client.SendRequestAsync("StartStream", null, cancellationToken);

    public Task StopStreamAsync(CancellationToken cancellationToken) =>
        _client.SendRequestAsync("StopStream", null, cancellationToken);

    public async Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken cancellationToken)
    {
        JsonElement? response = await _client.SendRequestAsync("GetStreamStatus", null, cancellationToken);
        JsonElement data = response ?? default;

        return new ObsStreamStatus(
            TryGetBool(data, "outputActive"),
            TryGetBool(data, "outputReconnecting"),
            TimeSpan.FromMilliseconds(TryGetLong(data, "outputDuration")),
            TryGetLong(data, "outputBytes"),
            TryGetInt(data, "outputSkippedFrames"),
            TryGetInt(data, "outputTotalFrames"));
    }

    public async Task<bool> EnsureSceneExistsAsync(string sceneName, CancellationToken cancellationToken)
    {
        JsonElement? response = await _client.SendRequestAsync("GetSceneList", null, cancellationToken);
        if (response is null || !response.Value.TryGetProperty("scenes", out JsonElement scenes))
        {
            return false;
        }

        foreach (JsonElement scene in scenes.EnumerateArray())
        {
            if (scene.TryGetProperty("sceneName", out JsonElement name)
                && string.Equals(name.GetString(), sceneName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetBool(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(propertyName, out JsonElement value)
        && value.ValueKind == JsonValueKind.True;

    private static int TryGetInt(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(propertyName, out JsonElement value)
        && value.TryGetInt32(out int result)
            ? result
            : 0;

    private static long TryGetLong(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(propertyName, out JsonElement value)
        && value.TryGetInt64(out long result)
            ? result
            : 0;
}
