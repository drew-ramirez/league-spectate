using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IRiotSpectatorClient
{
    Task<ActiveGame?> GetActiveGameAsync(string puuid, CancellationToken cancellationToken);
}
