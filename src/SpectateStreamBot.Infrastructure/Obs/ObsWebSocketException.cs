namespace SpectateStreamBot.Infrastructure.Obs;

public sealed class ObsWebSocketException : Exception
{
    public ObsWebSocketException(string message)
        : base(message)
    {
    }

    public ObsWebSocketException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
