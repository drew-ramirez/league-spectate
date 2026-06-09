using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IObsController
{
    Task SetSceneAsync(string sceneName, CancellationToken cancellationToken);

    Task StartStreamAsync(CancellationToken cancellationToken);

    Task StopStreamAsync(CancellationToken cancellationToken);

    Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken cancellationToken);

    Task<bool> EnsureSceneExistsAsync(string sceneName, CancellationToken cancellationToken);
}
