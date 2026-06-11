using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface IBetweenGamesScenePreparer
{
    Task<bool> PrepareAsync(RiotId target, MatchSummary? lastGame, CancellationToken cancellationToken);
}
