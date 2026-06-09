using SpectateStreamBot.Core.Models;

namespace SpectateStreamBot.Core.Ports;

public interface ISpectatorWindowController
{
    Task<bool> WaitForAndFocusAsync(TimeSpan timeout, CancellationToken cancellationToken);

    Task EnableDirectedCameraAsync(CancellationToken cancellationToken);

    Task<bool> FollowParticipantAsync(GameParticipant participant, RiotId? target, CancellationToken cancellationToken);
}
