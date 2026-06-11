namespace SpectateStreamBot.Infrastructure.Windows;

public interface IDesktopAutomation
{
    bool TryFindWindow(string processName, string titleContains, out IntPtr windowHandle);

    Task<bool> WaitForAndFocusAsync(IntPtr windowHandle, TimeSpan timeout, CancellationToken cancellationToken);

    bool IsForegroundWindow(IntPtr windowHandle);

    Task ClickClientRatioAsync(IntPtr windowHandle, double xRatio, double yRatio, CancellationToken cancellationToken);

    Task SendSelectAllAsync(CancellationToken cancellationToken);

    Task SendTextAsync(string text, CancellationToken cancellationToken);

    Task SendEnterAsync(CancellationToken cancellationToken);
}
