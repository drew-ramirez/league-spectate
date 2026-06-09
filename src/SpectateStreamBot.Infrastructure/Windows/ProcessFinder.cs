using System.Diagnostics;

namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class ProcessFinder
{
    public IReadOnlyList<Process> FindByName(string processName) =>
        Process.GetProcessesByName(processName);
}
