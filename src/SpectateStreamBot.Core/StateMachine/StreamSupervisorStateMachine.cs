namespace SpectateStreamBot.Core.StateMachine;

public sealed class StreamSupervisorStateMachine
{
    public BotState CurrentState { get; private set; } = BotState.OfflineIdle;

    public BotTransition Apply(BotEvent botEvent, DateTimeOffset occurredAt)
    {
        BotState from = CurrentState;
        BotState to = ResolveNextState(from, botEvent);
        CurrentState = to;
        return new BotTransition(from, botEvent, to, occurredAt);
    }

    private static BotState ResolveNextState(BotState state, BotEvent botEvent)
    {
        if (botEvent == BotEvent.FatalErrorOccurred)
        {
            return BotState.FatalError;
        }

        if (botEvent == BotEvent.ShutdownRequested)
        {
            return BotState.ShuttingDown;
        }

        if (botEvent == BotEvent.RecoverableErrorOccurred)
        {
            return BotState.RecoverableError;
        }

        return (state, botEvent) switch
        {
            (BotState.OfflineIdle, BotEvent.StartRequested) => BotState.Polling,
            (BotState.Polling, BotEvent.ActiveGameFound) => BotState.GameDetected,
            (BotState.GameDetected, BotEvent.LaunchRequested) => BotState.LaunchingSpectator,
            (BotState.LaunchingSpectator, BotEvent.SpectatorLaunched) => BotState.StreamStarting,
            (BotState.StreamStarting, BotEvent.StreamStarted) => BotState.InGame,
            (BotState.InGame, BotEvent.ActiveGameMissing) => BotState.GameEnded,
            (BotState.GameEnded, BotEvent.PostgameRequested) => BotState.FetchingPostgame,
            (BotState.FetchingPostgame, BotEvent.PostgameFetched) => BotState.BetweenGames,
            (BotState.BetweenGames, BotEvent.ActiveGameFound) => BotState.GameDetected,
            (BotState.BetweenGames, BotEvent.IdleTimeoutExpired) => BotState.IdleCountdown,
            (BotState.IdleCountdown, BotEvent.StreamStopped) => BotState.Polling,
            (BotState.RecoverableError, BotEvent.RetryReady) => BotState.Polling,
            _ => state
        };
    }
}
