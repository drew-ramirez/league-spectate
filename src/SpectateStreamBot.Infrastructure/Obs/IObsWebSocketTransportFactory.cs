namespace SpectateStreamBot.Infrastructure.Obs;

public interface IObsWebSocketTransportFactory
{
    IObsWebSocketTransport Create();
}
