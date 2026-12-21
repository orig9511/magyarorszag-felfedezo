using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momap.DataEngine.Ingestion;

namespace Momap.DataEngine;

public sealed class Worker(
    IServiceScopeFactory scopeFactory,
    DataEngineOptions options,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("Data Engine is disabled; no sources will be scheduled.");
        }
        else if (!options.NetworkFetchEnabled)
        {
            logger.LogInformation("Network fetching is disabled; no external source requests will be made.");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            if (options.Enabled && options.NetworkFetchEnabled)
            {
                await ProcessApprovedSourcesAsync(stoppingToken);
            }

            await Task.Delay(TimeSpan.FromSeconds(options.PollIntervalSeconds), stoppingToken);
        }
    }

    private async Task ProcessApprovedSourcesAsync(CancellationToken cancellationToken)
    {
        await using var sourceScope = scopeFactory.CreateAsyncScope();
        var store = sourceScope.ServiceProvider.GetService<IIngestionStore>();
        if (store is null)
        {
            logger.LogError("Data Engine is enabled but no database connection is configured.");
            return;
        }

        var sources = await store.GetEligibleSourcesAsync(cancellationToken);
        await Parallel.ForEachAsync(
            sources,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = options.MaxConcurrency,
                CancellationToken = cancellationToken
            },
            async (source, token) =>
            {
                await using var runScope = scopeFactory.CreateAsyncScope();
                var pipeline = runScope.ServiceProvider.GetRequiredService<IngestionPipeline>();
                try
                {
                    await pipeline.RunAsync(source, DateTimeOffset.UtcNow, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        "Scheduled source run failed. Source: {SourceId}; ErrorType: {ErrorType}",
                        source.Id,
                        exception.GetType().Name);
                }
            });
    }
}
