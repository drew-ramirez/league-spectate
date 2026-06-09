namespace SpectateStreamBot.Core.Ports;

public interface ISystemClock
{
    DateTimeOffset Now { get; }

    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}
