using SpectateStreamBot.Core.Models;
using Xunit;

namespace SpectateStreamBot.Core.Tests;

public sealed class MatchSummaryTests
{
    [Fact]
    public void Kda_UsesKillsAndAssistsWhenDeathsAreZero()
    {
        MatchSummary summary = CreateSummary(deaths: 0);

        Assert.Equal(14, summary.Kda);
    }

    [Fact]
    public void CreepScorePerMinute_UsesGameDuration()
    {
        MatchSummary summary = CreateSummary(creepScore: 240, duration: TimeSpan.FromMinutes(30));

        Assert.Equal(8, summary.CreepScorePerMinute);
    }

    [Fact]
    public void RollingStatsCalculator_ComputesRecentAverages()
    {
        MatchSummary first = CreateSummary(deaths: 2, creepScore: 240, duration: TimeSpan.FromMinutes(30));
        MatchSummary second = CreateSummary(deaths: 1, creepScore: 120, duration: TimeSpan.FromMinutes(20)) with
        {
            Win = false,
            DamageDealtToChampions = 10000
        };

        RollingStats stats = RollingStatsCalculator.FromRecent([first, second]);

        Assert.Equal(2, stats.Games);
        Assert.Equal(1, stats.Wins);
        Assert.Equal(1, stats.Losses);
        Assert.Equal(7, stats.AverageCreepScorePerMinute);
    }

    private static MatchSummary CreateSummary(
        int deaths = 2,
        int creepScore = 100,
        TimeSpan? duration = null) =>
        new(
            "NA1_1",
            new RiotId("FriendName", "NA1"),
            true,
            "Lux",
            8,
            deaths,
            6,
            creepScore,
            25000,
            20,
            "Ranked Solo",
            duration ?? TimeSpan.FromMinutes(25),
            DateTimeOffset.UnixEpoch);
}
