namespace SpectateStreamBot.Core.Models;

public sealed record StreamSession(
    Guid SessionId,
    ActiveGame ActiveGame,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt = null,
    int? ProcessId = null);
