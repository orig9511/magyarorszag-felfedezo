namespace Momap.DataEngine;

public sealed class Worker(ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Data Engine foundation started. No source adapters are registered; outbound fetching remains disabled.");

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
