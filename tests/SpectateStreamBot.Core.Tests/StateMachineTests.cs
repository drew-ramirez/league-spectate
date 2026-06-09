using SpectateStreamBot.Core.StateMachine;
using Xunit;

namespace SpectateStreamBot.Core.Tests;

public sealed class StateMachineTests
{
    [Fact]
    public void Apply_StartRequested_MovesOfflineIdleToPolling()
    {
        StreamSupervisorStateMachine stateMachine = new();

        BotTransition transition = stateMachine.Apply(BotEvent.StartRequested, DateTimeOffset.UnixEpoch);

        Assert.Equal(BotState.OfflineIdle, transition.From);
        Assert.Equal(BotState.Polling, transition.To);
        Assert.Equal(BotState.Polling, stateMachine.CurrentState);
    }

    [Fact]
    public void Apply_CoreHappyPath_ReachesBetweenGames()
    {
        StreamSupervisorStateMachine stateMachine = new();
        DateTimeOffset now = DateTimeOffset.UnixEpoch;

        stateMachine.Apply(BotEvent.StartRequested, now);
        stateMachine.Apply(BotEvent.ActiveGameFound, now);
        stateMachine.Apply(BotEvent.LaunchRequested, now);
        stateMachine.Apply(BotEvent.SpectatorLaunched, now);
        stateMachine.Apply(BotEvent.StreamStarted, now);
        stateMachine.Apply(BotEvent.ActiveGameMissing, now);
        stateMachine.Apply(BotEvent.PostgameRequested, now);
        stateMachine.Apply(BotEvent.PostgameFetched, now);

        Assert.Equal(BotState.BetweenGames, stateMachine.CurrentState);
    }

    [Fact]
    public void Apply_RecoverableError_CanRetryToPolling()
    {
        StreamSupervisorStateMachine stateMachine = new();

        stateMachine.Apply(BotEvent.RecoverableErrorOccurred, DateTimeOffset.UnixEpoch);
        stateMachine.Apply(BotEvent.RetryReady, DateTimeOffset.UnixEpoch);

        Assert.Equal(BotState.Polling, stateMachine.CurrentState);
    }
}
