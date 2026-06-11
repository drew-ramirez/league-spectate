using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.Porofessor;
using SpectateStreamBot.Infrastructure.Windows;
using Xunit;

namespace SpectateStreamBot.Infrastructure.Tests;

public sealed class PorofessorDesktopNavigatorTests
{
    [Fact]
    public async Task PrepareAsync_WhenDisabled_DoesNotTouchDesktop()
    {
        FakeDesktopAutomation desktop = new();
        PorofessorDesktopNavigator navigator = CreateNavigator(desktop, new PorofessorOptions());

        bool prepared = await navigator.PrepareAsync(CreateTarget(), null, CancellationToken.None);

        Assert.True(prepared);
        Assert.Empty(desktop.Events);
    }

    [Fact]
    public async Task PrepareAsync_WhenWindowMissing_ReturnsFalse()
    {
        FakeDesktopAutomation desktop = new() { WindowFound = false };
        PorofessorDesktopNavigator navigator = CreateNavigator(desktop, EnabledOptions());

        bool prepared = await navigator.PrepareAsync(CreateTarget(), null, CancellationToken.None);

        Assert.False(prepared);
        Assert.Equal(["find:Overwolf:Porofessor - Desktop"], desktop.Events);
    }

    [Fact]
    public async Task PrepareAsync_WhenFocusFails_ReturnsFalseBeforeInput()
    {
        FakeDesktopAutomation desktop = new() { FocusResult = false };
        PorofessorDesktopNavigator navigator = CreateNavigator(desktop, EnabledOptions());

        bool prepared = await navigator.PrepareAsync(CreateTarget(), null, CancellationToken.None);

        Assert.False(prepared);
        Assert.Equal(
            [
                "find:Overwolf:Porofessor - Desktop",
                "focus:123"
            ],
            desktop.Events);
    }

    [Fact]
    public async Task PrepareAsync_WhenForegroundCheckFails_ReturnsFalseBeforeInput()
    {
        FakeDesktopAutomation desktop = new() { Foreground = false };
        PorofessorDesktopNavigator navigator = CreateNavigator(desktop, EnabledOptions());

        bool prepared = await navigator.PrepareAsync(CreateTarget(), null, CancellationToken.None);

        Assert.False(prepared);
        Assert.Equal(
            [
                "find:Overwolf:Porofessor - Desktop",
                "focus:123",
                "foreground:123"
            ],
            desktop.Events);
    }

    [Fact]
    public async Task PrepareAsync_WhenReady_SearchesTargetAndClicksLatestMatch()
    {
        FakeDesktopAutomation desktop = new();
        PorofessorDesktopNavigator navigator = CreateNavigator(desktop, EnabledOptions());

        bool prepared = await navigator.PrepareAsync(CreateTarget(), null, CancellationToken.None);

        Assert.True(prepared);
        Assert.Equal(
            [
                "find:Overwolf:Porofessor - Desktop",
                "focus:123",
                "foreground:123",
                "click:0.78:0.02",
                "foreground:123",
                "select-all",
                "text:FriendName#NA1",
                "enter",
                "foreground:123",
                "click:0.25:0.65",
                "foreground:123"
            ],
            desktop.Events);
    }

    private static PorofessorDesktopNavigator CreateNavigator(
        FakeDesktopAutomation desktop,
        PorofessorOptions options) =>
        new(desktop, Options.Create(options), NullLogger<PorofessorDesktopNavigator>.Instance);

    private static PorofessorOptions EnabledOptions() =>
        new()
        {
            Enabled = true,
            AfterSearchDelayMilliseconds = 0,
            AfterRecentGameClickDelayMilliseconds = 0
        };

    private static RiotId CreateTarget() => new("FriendName", "NA1");

    private sealed class FakeDesktopAutomation : IDesktopAutomation
    {
        public bool WindowFound { get; set; } = true;

        public bool FocusResult { get; set; } = true;

        public bool Foreground { get; set; } = true;

        public List<string> Events { get; } = new();

        public bool TryFindWindow(string processName, string titleContains, out IntPtr windowHandle)
        {
            Events.Add($"find:{processName}:{titleContains}");
            windowHandle = WindowFound ? new IntPtr(123) : IntPtr.Zero;
            return WindowFound;
        }

        public Task<bool> WaitForAndFocusAsync(
            IntPtr windowHandle,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            Events.Add($"focus:{windowHandle}");
            return Task.FromResult(FocusResult);
        }

        public bool IsForegroundWindow(IntPtr windowHandle)
        {
            Events.Add($"foreground:{windowHandle}");
            return Foreground;
        }

        public Task ClickClientRatioAsync(
            IntPtr windowHandle,
            double xRatio,
            double yRatio,
            CancellationToken cancellationToken)
        {
            Events.Add($"click:{xRatio:0.00}:{yRatio:0.00}");
            return Task.CompletedTask;
        }

        public Task SendSelectAllAsync(CancellationToken cancellationToken)
        {
            Events.Add("select-all");
            return Task.CompletedTask;
        }

        public Task SendTextAsync(string text, CancellationToken cancellationToken)
        {
            Events.Add($"text:{text}");
            return Task.CompletedTask;
        }

        public Task SendEnterAsync(CancellationToken cancellationToken)
        {
            Events.Add("enter");
            return Task.CompletedTask;
        }
    }
}
