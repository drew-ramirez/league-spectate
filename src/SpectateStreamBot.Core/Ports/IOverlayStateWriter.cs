using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IOverlayStateWriter
{
    Task WriteAsync(OverlayState state, CancellationToken cancellationToken);
}
