using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;

namespace SpectateStreamBot.Infrastructure.League;

public sealed class SpectatorCameraTargetResolver
{
    private static readonly string[] GameplayStartedMarkers =
    [
        "Received Game Start Packet",
        "GAMESTATE_GAMELOOP"
    ];

    private static readonly Regex RosterLineRegex = new(
        @"CONNECTION READY \| Team(?<team>Order|Chaos) (?<order>[0-4])\) '(?<riotId>.*?)' - Champion\(.*?\).*?TeamBuilderRole\((?<role>[^)]+)\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly LeagueOptions _options;

    public SpectatorCameraTargetResolver(IOptions<LeagueOptions> options)
    {
        _options = options.Value;
    }

    public bool TryResolveSlot(RiotId? target, out int slot)
    {
        slot = 0;
        if (target is null)
        {
            return false;
        }

        string? gameLogsDirectory = GetGameLogsDirectory();
        if (string.IsNullOrWhiteSpace(gameLogsDirectory) || !Directory.Exists(gameLogsDirectory))
        {
            return false;
        }

        foreach (FileInfo logFile in GetRecentR3dLogs(gameLogsDirectory))
        {
            if (TryResolveSlotFromLog(logFile.FullName, target, out slot))
            {
                return true;
            }
        }

        return false;
    }

    private string? GetGameLogsDirectory()
    {
        string? gameDirectory = Path.GetDirectoryName(_options.ExecutablePath);
        if (gameDirectory is null)
        {
            return null;
        }

        DirectoryInfo? installDirectory = Directory.GetParent(gameDirectory);
        return installDirectory is null
            ? null
            : Path.Combine(installDirectory.FullName, "Logs", "GameLogs");
    }

    private static IEnumerable<FileInfo> GetRecentR3dLogs(string gameLogsDirectory) =>
        new DirectoryInfo(gameLogsDirectory)
            .EnumerateDirectories()
            .OrderByDescending(directory => directory.LastWriteTimeUtc)
            .Take(1)
            .SelectMany(directory => directory.EnumerateFiles("*r3dlog.txt"))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Take(1);

    private static bool TryResolveSlotFromLog(string logPath, RiotId target, out int slot)
    {
        slot = 0;
        int resolvedSlot = 0;
        bool gameplayStarted = false;
        using FileStream stream = new(
            logPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        while (reader.ReadLine() is { } line)
        {
            if (GameplayStartedMarkers.Any(marker => line.Contains(marker, StringComparison.Ordinal)))
            {
                gameplayStarted = true;
            }

            Match match = RosterLineRegex.Match(line);
            if (!match.Success)
            {
                continue;
            }

            if (!string.Equals(match.Groups["riotId"].Value, target.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int roleIndex = RoleIndex(match.Groups["role"].Value);
            if (roleIndex < 0)
            {
                roleIndex = int.Parse(match.Groups["order"].Value);
            }

            int baseSlot = string.Equals(match.Groups["team"].Value, "Order", StringComparison.Ordinal)
                ? 1
                : 6;
            resolvedSlot = baseSlot + roleIndex;
        }

        if (gameplayStarted && resolvedSlot is >= 1 and <= 10)
        {
            slot = resolvedSlot;
            return true;
        }

        return false;
    }

    private static int RoleIndex(string role) =>
        role.ToUpperInvariant() switch
        {
            "TOP" => 0,
            "JUNGLE" => 1,
            "MIDDLE" => 2,
            "BOTTOM" => 3,
            "UTILITY" => 4,
            "SUPPORT" => 4,
            _ => -1
        };
}
