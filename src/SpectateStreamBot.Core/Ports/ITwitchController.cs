namespace SpectateStreamBot.Core.Ports;

public interface ITwitchController
{
    Task UpdateChannelMetadataAsync(string title, string? gameId, CancellationToken cancellationToken);

    Task<bool> IsLiveAsync(CancellationToken cancellationToken);
}
