namespace SpectateStreamBot.Core.StateMachine;

public sealed record BotTransition(
    BotState From,
    BotEvent Event,
    BotState To,
    DateTimeOffset OccurredAt);
