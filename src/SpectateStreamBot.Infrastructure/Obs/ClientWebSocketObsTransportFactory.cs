namespace SpectateStreamBot.Infrastructure.Obs;

public sealed class ClientWebSocketObsTransportFactory : IObsWebSocketTransportFactory
{
    public IObsWebSocketTransport Create() => new ClientWebSocketObsTransport();
}
