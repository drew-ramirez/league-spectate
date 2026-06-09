namespace SpectateStreamBot.Infrastructure.Obs;

public interface IObsWebSocketTransport : IAsyncDisposable
{
    Task ConnectAsync(Uri uri, CancellationToken cancellationToken);

    Task SendAsync(string message, CancellationToken cancellationToken);

    Task<string> ReceiveAsync(CancellationToken cancellationToken);
}
