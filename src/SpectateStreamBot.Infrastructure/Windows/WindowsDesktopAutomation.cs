namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class WindowsDesktopAutomation : IDesktopAutomation
{
    private readonly WindowFinder _windowFinder;
    private readonly WindowFocusService _windowFocusService;
    private readonly MouseInputSender _mouseInputSender;
    private readonly KeyboardInputSender _keyboardInputSender;

    public WindowsDesktopAutomation(
        WindowFinder windowFinder,
        WindowFocusService windowFocusService,
        MouseInputSender mouseInputSender,
        KeyboardInputSender keyboardInputSender)
    {
        _windowFinder = windowFinder;
        _windowFocusService = windowFocusService;
        _mouseInputSender = mouseInputSender;
        _keyboardInputSender = keyboardInputSender;
    }

    public bool TryFindWindow(string processName, string titleContains, out IntPtr windowHandle) =>
        _windowFinder.TryFindWindow(processName, titleContains, out windowHandle);

    public async Task<bool> WaitForAndFocusAsync(
        IntPtr windowHandle,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_windowFocusService.TryFocusWindow(windowHandle))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
                if (_windowFocusService.IsForegroundWindow(windowHandle))
                {
                    return true;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        return false;
    }

    public bool IsForegroundWindow(IntPtr windowHandle) =>
        _windowFocusService.IsForegroundWindow(windowHandle);

    public Task ClickClientRatioAsync(
        IntPtr windowHandle,
        double xRatio,
        double yRatio,
        CancellationToken cancellationToken) =>
        _mouseInputSender.ClickClientRatioAsync(windowHandle, xRatio, yRatio, cancellationToken);

    public Task SendSelectAllAsync(CancellationToken cancellationToken) =>
        _keyboardInputSender.SendSelectAllAsync(cancellationToken);

    public Task SendTextAsync(string text, CancellationToken cancellationToken) =>
        _keyboardInputSender.SendTextAsync(text, cancellationToken);

    public Task SendEnterAsync(CancellationToken cancellationToken) =>
        _keyboardInputSender.SendEnterAsync(cancellationToken);
}
