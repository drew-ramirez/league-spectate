using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Windows;

namespace SpectateStreamBot.Infrastructure.League;

public sealed class WindowsSpectatorWindowController : ISpectatorWindowController
{
    private readonly WindowFinder _windowFinder;
    private readonly WindowFocusService _windowFocusService;
    private readonly KeyboardInputSender _keyboardInputSender;
    private readonly SpectatorCameraTargetResolver _targetResolver;

    public WindowsSpectatorWindowController(
        WindowFinder windowFinder,
        WindowFocusService windowFocusService,
        KeyboardInputSender keyboardInputSender,
        SpectatorCameraTargetResolver targetResolver)
    {
        _windowFinder = windowFinder;
        _windowFocusService = windowFocusService;
        _keyboardInputSender = keyboardInputSender;
        _targetResolver = targetResolver;
    }

    public async Task<bool> WaitForAndFocusAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_windowFinder.TryFindSpectatorWindow(out IntPtr handle)
                && _windowFocusService.TryFocusWindow(handle))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
                if (_windowFocusService.IsForegroundWindow(handle))
                {
                    return true;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        return false;
    }

    public Task EnableDirectedCameraAsync(CancellationToken cancellationToken) =>
        _keyboardInputSender.SendKeyAsync("D", cancellationToken);

    public async Task<bool> FollowParticipantAsync(GameParticipant participant, RiotId? target, CancellationToken cancellationToken)
    {
        if (!_targetResolver.TryResolveSlot(target, out int slot))
        {
            return false;
        }

        string key = SlotToSpectatorKey(slot);
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (!_windowFinder.TryFindSpectatorWindow(out IntPtr handle)
            || !_windowFocusService.TryFocusWindow(handle))
        {
            return false;
        }

        await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        if (!_windowFocusService.IsForegroundWindow(handle))
        {
            return false;
        }

        await _keyboardInputSender.SendKeysAsync([key, key, "F7"], TimeSpan.FromMilliseconds(75), cancellationToken);
        return true;
    }

    private static string SlotToSpectatorKey(int slot) =>
        slot switch
        {
            >= 1 and <= 5 => slot.ToString(),
            6 => "Q",
            7 => "W",
            8 => "E",
            9 => "R",
            10 => "T",
            _ => ""
        };
}
