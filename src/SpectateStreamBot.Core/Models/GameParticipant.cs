namespace SpectateStreamBot.Core.Models;

public sealed record GameParticipant(
    string? Puuid,
    string? SummonerName,
    string? ChampionName,
    int ChampionId,
    int TeamId,
    int ParticipantIndex);
