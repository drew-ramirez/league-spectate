using System.Diagnostics;

namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class WindowFinder
{
    public bool TryFindSpectatorWindow(out IntPtr windowHandle)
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
                if (string.Equals(process.ProcessName, "League of Legends", StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add((handle, process.StartTime));
                }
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
}
