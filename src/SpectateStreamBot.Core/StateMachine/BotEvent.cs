namespace SpectateStreamBot.Core.StateMachine;

public enum BotEvent
{
    StartRequested,
    ActiveGameFound,
    LaunchRequested,
    SpectatorLaunched,
    StreamStarted,
    ActiveGameMissing,
    PostgameRequested,
    PostgameFetched,
    IdleTimeoutExpired,
    StreamStopped,
    RecoverableErrorOccurred,
    RetryReady,
    FatalErrorOccurred,
    ShutdownRequested
}
