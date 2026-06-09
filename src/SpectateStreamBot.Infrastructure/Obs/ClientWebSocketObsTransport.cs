using System.Net.WebSockets;
using System.Text;

namespace SpectateStreamBot.Infrastructure.Obs;

public sealed class ClientWebSocketObsTransport : IObsWebSocketTransport
{
    private readonly ClientWebSocket _webSocket = new();

    public Task ConnectAsync(Uri uri, CancellationToken cancellationToken) =>
        _webSocket.ConnectAsync(uri, cancellationToken);

    public async Task SendAsync(string message, CancellationToken cancellationToken)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        await _webSocket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
    }

    public async Task<string> ReceiveAsync(CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[8192];
        using MemoryStream stream = new();

        WebSocketReceiveResult result;
        do
        {
            result = await _webSocket.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                string closeStatus = result.CloseStatus is null ? "unknown" : ((int)result.CloseStatus.Value).ToString();
                string description = string.IsNullOrWhiteSpace(result.CloseStatusDescription)
                    ? "No close description was provided."
                    : result.CloseStatusDescription;
                throw new ObsWebSocketException($"OBS WebSocket closed the connection. Close status: {closeStatus}. {description}");
            }

            stream.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public ValueTask DisposeAsync()
    {
        _webSocket.Dispose();
        return ValueTask.CompletedTask;
    }
}
