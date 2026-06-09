namespace SpectateStreamBot.Core.Models;

public sealed record ObsStreamStatus(
    bool OutputActive,
    bool OutputReconnecting,
    TimeSpan OutputDuration,
    long OutputBytes,
    int OutputSkippedFrames,
    int OutputTotalFrames);
