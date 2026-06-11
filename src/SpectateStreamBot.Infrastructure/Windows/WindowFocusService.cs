namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class WindowFocusService
{
    public bool IsForegroundWindow(IntPtr handle) =>
        NativeMethods.GetForegroundWindow() == handle;

    public bool TryFocusWindow(IntPtr handle)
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
