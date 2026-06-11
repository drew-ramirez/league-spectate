using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.League;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class SpectatorCameraTargetResolverTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    [Fact]
    public void TryResolveSlot_WithBlueTopRosterLine_ReturnsSlotOne()
    {
        SpectatorCameraTargetResolver resolver = CreateResolver(
            [
                "CONNECTION READY | TeamOrder 0) 'Katsuneri#keb' - Champion(Ornn) SkinID(0) TeamBuilderRole(TOP) PUUID() ConnectionState(Disconnected)",
                "FLOW| Switching Game State from GAMESTATE_SPAWN to GAMESTATE_GAMELOOP for reason Received Game Start Packet."
            ]);

        bool resolved = resolver.TryResolveSlot(new RiotId("Katsuneri", "keb"), out int slot);

        Assert.True(resolved);
        Assert.Equal(1, slot);
    }

    [Fact]
    public void TryResolveSlot_WithRedSupportRosterLine_ReturnsSlotTen()
    {
        SpectatorCameraTargetResolver resolver = CreateResolver(
            [
                "CONNECTION READY | TeamChaos 4) 'Support Name#NA1' - Champion(Sona) SkinID(17) TeamBuilderRole(UTILITY) PUUID() ConnectionState(Disconnected)",
                "FLOW| Switching Game State from GAMESTATE_SPAWN to GAMESTATE_GAMELOOP for reason Received Game Start Packet."
            ]);

        bool resolved = resolver.TryResolveSlot(new RiotId("Support Name", "NA1"), out int slot);

        Assert.True(resolved);
        Assert.Equal(10, slot);
    }

    [Fact]
    public void TryResolveSlot_WhenTargetIsMissing_ReturnsFalse()
    {
        SpectatorCameraTargetResolver resolver = CreateResolver(
            [
                "CONNECTION READY | TeamOrder 0) 'Someone Else#NA1' - Champion(Ornn) SkinID(0) TeamBuilderRole(TOP) PUUID() ConnectionState(Disconnected)",
                "FLOW| Switching Game State from GAMESTATE_SPAWN to GAMESTATE_GAMELOOP for reason Received Game Start Packet."
            ]);

        bool resolved = resolver.TryResolveSlot(new RiotId("Katsuneri", "keb"), out int slot);

        Assert.False(resolved);
        Assert.Equal(0, slot);
    }

    [Fact]
    public void TryResolveSlot_BeforeGameplayStarts_ReturnsFalse()
    {
        SpectatorCameraTargetResolver resolver = CreateResolver(
            [
                "CONNECTION READY | TeamChaos 0) 'Katsuneri#keb' - Champion(Jax) SkinID(0) TeamBuilderRole(TOP) PUUID() ConnectionState(Disconnected)"
            ]);

        bool resolved = resolver.TryResolveSlot(new RiotId("Katsuneri", "keb"), out int slot);

        Assert.False(resolved);
        Assert.Equal(0, slot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private SpectatorCameraTargetResolver CreateResolver(IReadOnlyCollection<string> logLines)
    {
        string gameDirectory = Path.Combine(_tempDirectory, "League of Legends", "Game");
        string logsDirectory = Path.Combine(_tempDirectory, "League of Legends", "Logs", "GameLogs", "2026-06-08T14-30-13");
        Directory.CreateDirectory(gameDirectory);
        Directory.CreateDirectory(logsDirectory);
        File.WriteAllText(
            Path.Combine(logsDirectory, "2026-06-08T14-30-13_r3dlog.txt"),
            string.Join(Environment.NewLine, logLines) + Environment.NewLine);

        LeagueOptions options = new()
        {
            ExecutablePath = Path.Combine(gameDirectory, "League of Legends.exe")
        };
        return new SpectatorCameraTargetResolver(Options.Create(options));
    }
}
