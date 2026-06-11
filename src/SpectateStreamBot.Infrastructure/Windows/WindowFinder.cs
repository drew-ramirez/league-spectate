using System.Diagnostics;
using System.Text;

namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class WindowFinder
{
    public bool TryFindSpectatorWindow(out IntPtr windowHandle) =>
        TryFindWindow("League of Legends", null, out windowHandle);

    public bool TryFindWindow(string processName, string? titleContains, out IntPtr windowHandle)
    {
        List<(IntPtr Handle, DateTime StartTime)> candidates = new();
        NativeMethods.EnumWindows((handle, _) =>
        {
            if (!NativeMethods.IsWindowVisible(handle))
            {
                return true;
            }

            NativeMethods.GetWindowThreadProcessId(handle, out uint processId);
            if (processId == 0)
            {
                return true;
            }

            try
            {
                using Process process = Process.GetProcessById((int)processId);
                if (!string.Equals(process.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (!string.IsNullOrWhiteSpace(titleContains)
                    && !GetWindowTitle(handle).Contains(titleContains, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                candidates.Add((handle, process.StartTime));
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }

            return true;
        }, IntPtr.Zero);

        windowHandle = candidates
            .OrderByDescending(candidate => candidate.StartTime)
            .Select(candidate => candidate.Handle)
            .FirstOrDefault();
        return windowHandle != IntPtr.Zero;
    }

    private static string GetWindowTitle(IntPtr handle)
    {
        int length = NativeMethods.GetWindowTextLength(handle);
        if (length <= 0)
        {
            return string.Empty;
        }

        StringBuilder builder = new(length + 1);
        return NativeMethods.GetWindowText(handle, builder, builder.Capacity) <= 0
            ? string.Empty
            : builder.ToString();
    }
}
