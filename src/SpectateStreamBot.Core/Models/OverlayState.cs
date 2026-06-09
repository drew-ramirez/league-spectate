namespace SpectateStreamBot.Core.Models;

public sealed record OverlayState(
    string Status,
    RiotId Target,
    string? ChampionName,
    string? QueueName,
    TimeSpan? GameTimer,
    IReadOnlyList<GameParticipant> Participants,
    MatchSummary? LastGame,
    RollingStats? RollingStats,
    string? ErrorMessage);

public sealed record RollingStats(
    int Games,
    int Wins,
    int Losses,
    double AverageKda,
    double AverageCreepScorePerMinute,
    double AverageDamage);
