using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class SpectatorCommandBuilderTests
{
    [Fact]
    public void Build_ReplacesConfiguredPlaceholders()
    {
        LeagueOptions options = new()
        {
            ExecutablePath = "C:/League/League of Legends.exe",
            SpectatorCommandTemplate = "\"{ExecutablePath}\" spectator {SpectatorHost} {EncryptionKey} {GameId} {PlatformId}"
        };
        SpectatorCommandBuilder builder = new(Options.Create(options));
        ActiveGame activeGame = new(
            123,
            "NA1",
            420,
            DateTimeOffset.UnixEpoch,
            TimeSpan.Zero,
            "spectator.na1.lol.pvp.net:8080",
            "secret",
            Array.Empty<GameParticipant>());

        SpectatorCommand command = builder.Build(activeGame);

        Assert.Equal("\"C:/League/League of Legends.exe\" spectator spectator.na1.lol.pvp.net:8080 secret 123 NA1", command.CommandLine);
        Assert.Equal("C:/League/League of Legends.exe", command.FileName);
        Assert.Equal(["spectator spectator.na1.lol.pvp.net:8080 secret 123 NA1", "-UseRads"], command.Arguments);
    }

    [Theory]
    [InlineData("na1", "spectator.na1.lol.pvp.net:8080")]
    [InlineData("euw1", "spectator.euw1.lol.pvp.net:8080")]
    [InlineData("kr", "spectator.kr.lol.pvp.net:8080")]
    public void GetHost_UsesPvpSpectatorGrid(string platform, string expected)
    {
        Assert.Equal(expected, SpectatorHostMap.GetHost(platform));
    }
}
