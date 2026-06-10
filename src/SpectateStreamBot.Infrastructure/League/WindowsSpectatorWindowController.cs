using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Windows;

namespace SpectateStreamBot.Infrastructure.League;

public sealed class WindowsSpectatorWindowController : ISpectatorWindowController
{
    private readonly WindowFinder _windowFinder;
    private readonly KeyboardInputSender _keyboardInputSender;
    private readonly SpectatorCameraTargetResolver _targetResolver;

    public WindowsSpectatorWindowController(
        WindowFinder windowFinder,
        KeyboardInputSender keyboardInputSender,
        SpectatorCameraTargetResolver targetResolver)
    {
        _windowFinder = windowFinder;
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
                && FocusSpectatorWindow(handle))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
                if (NativeMethods.GetForegroundWindow() == handle)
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
            || !FocusSpectatorWindow(handle))
        {
            return false;
        }

        await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        if (NativeMethods.GetForegroundWindow() != handle)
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

    private static bool FocusSpectatorWindow(IntPtr handle)
    {
        const int showRestore = 9;
        NativeMethods.ShowWindow(handle, showRestore);

        if (NativeMethods.SetForegroundWindow(handle)
            && NativeMethods.GetForegroundWindow() == handle)
        {
            return true;
        }

        uint currentThreadId = NativeMethods.GetCurrentThreadId();
        uint targetThreadId = NativeMethods.GetWindowThreadProcessId(handle, out _);
        IntPtr foregroundWindow = NativeMethods.GetForegroundWindow();
        uint foregroundThreadId = foregroundWindow == IntPtr.Zero
            ? 0
            : NativeMethods.GetWindowThreadProcessId(foregroundWindow, out _);

        bool attachedToTarget = false;
        bool attachedToForeground = false;
        try
        {
            if (targetThreadId != 0 && targetThreadId != currentThreadId)
            {
                attachedToTarget = NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, true);
            }

            if (foregroundThreadId != 0
                && foregroundThreadId != currentThreadId
                && foregroundThreadId != targetThreadId)
            {
                attachedToForeground = NativeMethods.AttachThreadInput(currentThreadId, foregroundThreadId, true);
            }

            NativeMethods.BringWindowToTop(handle);
            NativeMethods.SetActiveWindow(handle);
            NativeMethods.SetFocus(handle);
            bool foregroundSet = NativeMethods.SetForegroundWindow(handle);
            return NativeMethods.GetForegroundWindow() == handle || foregroundSet;
        }
        finally
        {
            if (attachedToForeground)
            {
                NativeMethods.AttachThreadInput(currentThreadId, foregroundThreadId, false);
            }

            if (attachedToTarget)
            {
                NativeMethods.AttachThreadInput(currentThreadId, targetThreadId, false);
            }
        }
    }
}
