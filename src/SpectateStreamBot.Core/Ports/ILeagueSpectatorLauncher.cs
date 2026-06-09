using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface ILeagueSpectatorLauncher
{
    Task<StreamSession> LaunchAsync(
        ActiveGame activeGame,
        RiotId? target,
        string? targetPuuid,
        CancellationToken cancellationToken);

    bool IsSessionRunning(StreamSession session);

    SpectatorSessionState GetSessionState(StreamSession session);

    Task StopSessionAsync(StreamSession session, CancellationToken cancellationToken);
}
