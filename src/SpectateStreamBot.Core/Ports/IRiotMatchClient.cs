using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IRiotMatchClient
{
    Task<IReadOnlyList<string>> GetRecentMatchIdsAsync(string puuid, int count, CancellationToken cancellationToken);

    Task<MatchSummary?> GetMatchSummaryAsync(
        string matchId,
        RiotId riotId,
        string targetPuuid,
        CancellationToken cancellationToken);
}
