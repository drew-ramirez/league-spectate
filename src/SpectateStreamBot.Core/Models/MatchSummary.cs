namespace SpectateStreamBot.Core.Models;

public sealed record MatchSummary(
    string MatchId,
    RiotId RiotId,
    bool Win,
    string ChampionName,
    int Kills,
    int Deaths,
    int Assists,
    int CreepScore,
    int DamageDealtToChampions,
    int VisionScore,
    string QueueName,
    TimeSpan GameDuration,
    DateTimeOffset EndedAt)
{
    public double Kda => Deaths == 0 ? Kills + Assists : (Kills + Assists) / (double)Deaths;

    public double CreepScorePerMinute =>
        GameDuration.TotalMinutes <= 0 ? 0 : CreepScore / GameDuration.TotalMinutes;
}
