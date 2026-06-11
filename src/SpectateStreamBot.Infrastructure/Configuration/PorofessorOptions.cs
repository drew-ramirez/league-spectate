namespace SpectateStreamBot.Infrastructure.Configuration;

public sealed class PorofessorOptions
{
    public bool Enabled { get; init; }

    public string ProcessName { get; init; } = "Overwolf";

    public string WindowTitleContains { get; init; } = "Porofessor - Desktop";

    public bool SearchTargetBeforeClick { get; init; } = true;

    public double SearchBoxXRatio { get; init; } = 0.78;

    public double SearchBoxYRatio { get; init; } = 0.02;

    public double RecentGameXRatio { get; init; } = 0.25;

    public double RecentGameYRatio { get; init; } = 0.65;

    public int FocusTimeoutSeconds { get; init; } = 8;

    public int AfterSearchDelayMilliseconds { get; init; } = 2000;

    public int AfterRecentGameClickDelayMilliseconds { get; init; } = 2500;
}
