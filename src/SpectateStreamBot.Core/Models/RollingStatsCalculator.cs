namespace SpectateStreamBot.Core.Models;

public static class RollingStatsCalculator
{
    public static RollingStats FromRecent(IReadOnlyList<MatchSummary> summaries)
    {
        if (summaries.Count == 0)
        {
            return new RollingStats(0, 0, 0, 0, 0, 0);
        }

        int wins = summaries.Count(summary => summary.Win);
        return new RollingStats(
            summaries.Count,
            wins,
            summaries.Count - wins,
            summaries.Average(summary => summary.Kda),
            summaries.Average(summary => summary.CreepScorePerMinute),
            summaries.Average(summary => summary.DamageDealtToChampions));
    }
}
