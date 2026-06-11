using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SpectateStreamBot.Core.Models;
using SpectateStreamBot.Core.Ports;
using SpectateStreamBot.Infrastructure.Configuration;
using SpectateStreamBot.Infrastructure.Windows;

namespace SpectateStreamBot.Infrastructure.Porofessor;

public sealed class PorofessorDesktopNavigator : IBetweenGamesScenePreparer
{
    private readonly IDesktopAutomation _desktopAutomation;
    private readonly PorofessorOptions _options;
    private readonly ILogger<PorofessorDesktopNavigator> _logger;

    public PorofessorDesktopNavigator(
        IDesktopAutomation desktopAutomation,
        IOptions<PorofessorOptions> options,
        ILogger<PorofessorDesktopNavigator> logger)
    {
        _desktopAutomation = desktopAutomation;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<bool> PrepareAsync(
        RiotId target,
        MatchSummary? lastGame,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return true;
        }

        try
        {
            if (!_desktopAutomation.TryFindWindow(
                    _options.ProcessName,
                    _options.WindowTitleContains,
                    out IntPtr windowHandle))
            {
                _logger.LogWarning(
                    "Porofessor window was not found. ProcessName={ProcessName}; WindowTitleContains={WindowTitleContains}.",
                    _options.ProcessName,
                    _options.WindowTitleContains);
                return false;
            }

            bool focused = await _desktopAutomation.WaitForAndFocusAsync(
                windowHandle,
                TimeSpan.FromSeconds(Math.Max(1, _options.FocusTimeoutSeconds)),
                cancellationToken);
            if (!focused || !_desktopAutomation.IsForegroundWindow(windowHandle))
            {
                _logger.LogWarning("Porofessor window was found but could not be focused.");
                return false;
            }

            if (_options.SearchTargetBeforeClick)
            {
                await _desktopAutomation.ClickClientRatioAsync(
                    windowHandle,
                    _options.SearchBoxXRatio,
                    _options.SearchBoxYRatio,
                    cancellationToken);
                if (!_desktopAutomation.IsForegroundWindow(windowHandle))
                {
                    _logger.LogWarning("Porofessor lost foreground focus before target search input.");
                    return false;
                }

                await _desktopAutomation.SendSelectAllAsync(cancellationToken);
                await _desktopAutomation.SendTextAsync($"{target.GameName}#{target.TagLine}", cancellationToken);
                await _desktopAutomation.SendEnterAsync(cancellationToken);
                await DelayAsync(_options.AfterSearchDelayMilliseconds, cancellationToken);
            }

            if (!_desktopAutomation.IsForegroundWindow(windowHandle))
            {
                _logger.LogWarning("Porofessor lost foreground focus before recent-game navigation.");
                return false;
            }

            await _desktopAutomation.ClickClientRatioAsync(
                windowHandle,
                _options.RecentGameXRatio,
                _options.RecentGameYRatio,
                cancellationToken);
            await DelayAsync(_options.AfterRecentGameClickDelayMilliseconds, cancellationToken);

            return _desktopAutomation.IsForegroundWindow(windowHandle);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Porofessor between-games scene preparation failed.");
            return false;
        }
    }

    private static Task DelayAsync(int milliseconds, CancellationToken cancellationToken) =>
        milliseconds <= 0
            ? Task.CompletedTask
            : Task.Delay(TimeSpan.FromMilliseconds(milliseconds), cancellationToken);
}
