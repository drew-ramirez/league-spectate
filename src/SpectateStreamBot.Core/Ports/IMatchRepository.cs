using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IMatchRepository
{
    Task SaveAsync(MatchSummary summary, CancellationToken cancellationToken);

    Task<IReadOnlyList<MatchSummary>> GetRecentAsync(RiotId riotId, int count, CancellationToken cancellationToken);
}
