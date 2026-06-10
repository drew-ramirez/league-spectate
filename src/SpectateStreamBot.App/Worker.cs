using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SpectateStreamBot.App;

public sealed class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly StreamSupervisor _supervisor;

    public Worker(ILogger<Worker> logger, StreamSupervisor supervisor)
    {
        _logger = logger;
        _supervisor = supervisor;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting spectate supervisor.");
        await _supervisor.RunAsync(stoppingToken);
    }
}
