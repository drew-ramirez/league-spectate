using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using Microsoft.Extensions.Logging;

namespace SpectateStreamBot.Infrastructure.League;

public sealed class CameraFollowService
{
    private readonly ISpectatorWindowController _windowController;
    private readonly ILogger<CameraFollowService> _logger;
    private readonly CameraFollowTiming _timing;

    public CameraFollowService(
        ISpectatorWindowController windowController,
        ILogger<CameraFollowService> logger)
        : this(windowController, logger, CameraFollowTiming.Default)
    {
    }

    public CameraFollowService(
        ISpectatorWindowController windowController,
        ILogger<CameraFollowService> logger,
        CameraFollowTiming timing)
    {
        _windowController = windowController;
        _logger = logger;
        _timing = timing;
    }

    public async Task<bool> TryApplyInitialCameraAsync(
        GameParticipant? target,
        RiotId? targetRiotId,
        bool preferDirectedCamera,
        bool targetFollowEnabled,
        CancellationToken cancellationToken)
    {
        await Task.Delay(_timing.InitialDelay, cancellationToken);

        DateTimeOffset deadline = DateTimeOffset.UtcNow + _timing.RetryDuration;
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (!await _windowController.WaitForAndFocusAsync(_timing.FocusAttemptTimeout, cancellationToken))
            {
                await Task.Delay(_timing.RetryDelay, cancellationToken);
                continue;
            }

            if (targetFollowEnabled && target is not null)
            {
                if (await _windowController.FollowParticipantAsync(target, targetRiotId, cancellationToken))
                {
                    _logger.LogInformation("Camera lock hotkeys sent for {Target}.", targetRiotId);
                    return true;
                }
            }
            else if (preferDirectedCamera)
            {
                await _windowController.EnableDirectedCameraAsync(cancellationToken);
                _logger.LogInformation("Directed camera hotkey sent.");
                return true;
            }

            await Task.Delay(_timing.RetryDelay, cancellationToken);
        }

        _logger.LogWarning(
            "Could not focus spectator window or resolve camera slot for {Target}; camera hotkeys were not sent.",
            targetRiotId);
        return false;
    }
}

public sealed record CameraFollowTiming(
    TimeSpan InitialDelay,
    TimeSpan FocusAttemptTimeout,
    TimeSpan RetryDuration,
    TimeSpan RetryDelay)
{
    public static CameraFollowTiming Default { get; } = new(
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(180),
        TimeSpan.FromSeconds(2));
}
