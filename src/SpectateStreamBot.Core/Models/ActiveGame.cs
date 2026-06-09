namespace SpectateStreamBot.Core.Models;

public sealed record ActiveGame(
    long GameId,
    string PlatformId,
    long GameQueueConfigId,
    DateTimeOffset GameStartTime,
    TimeSpan GameLength,
    string SpectatorHost,
    string EncryptionKey,
    IReadOnlyList<GameParticipant> Participants);
