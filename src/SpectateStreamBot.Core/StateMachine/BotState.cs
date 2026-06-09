namespace SpectateStreamBot.Core.StateMachine;

public enum BotState
{
    OfflineIdle,
    Polling,
    GameDetected,
    LaunchingSpectator,
    StreamStarting,
    InGame,
    GameEnded,
    FetchingPostgame,
    BetweenGames,
    IdleCountdown,
    ShuttingDown,
    RecoverableError,
    FatalError
}
