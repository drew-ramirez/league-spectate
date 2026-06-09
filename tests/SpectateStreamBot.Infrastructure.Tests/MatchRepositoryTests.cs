using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.Storage;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class MatchRepositoryTests
{
    [Fact]
    public async Task SaveAsync_ThenGetRecentAsync_ReturnsSavedSummary()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"spectate-test-{Guid.NewGuid():N}.sqlite3");
        MatchRepository repository = new(new SqliteConnectionFactory(Options.Create(new StorageOptions
        {
            ConnectionString = $"Data Source={databasePath}"
        })));
        RiotId riotId = new("FriendName", "NA1");
        MatchSummary summary = new(
            "NA1_1",
            riotId,
            true,
            "Lux",
            5,
            1,
            9,
            180,
            22000,
            30,
            "Ranked Solo",
            TimeSpan.FromMinutes(30),
            DateTimeOffset.UnixEpoch);

        await repository.SaveAsync(summary, CancellationToken.None);
        IReadOnlyList<MatchSummary> recent = await repository.GetRecentAsync(riotId, 5, CancellationToken.None);

        Assert.Single(recent);
        Assert.Equal("NA1_1", recent[0].MatchId);
    }
}
