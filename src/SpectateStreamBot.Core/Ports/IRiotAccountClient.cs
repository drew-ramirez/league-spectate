using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IRiotAccountClient
{
    Task<string> ResolvePuuidAsync(RiotId riotId, CancellationToken cancellationToken);
}
