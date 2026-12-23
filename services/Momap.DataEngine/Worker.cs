using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Publication;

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
            logger.LogInformation("Data Engine is disabled; no acquisitions or lifecycle writes will run.");
            return;
        }

        if (!options.NetworkFetchEnabled)
        {
            logger.LogInformation("Network fetching is disabled; no external source requests will be made.");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await ExpireEventsAsync(stoppingToken);
            if (options.NetworkFetchEnabled)
            {
                await ProcessApprovedSourcesAsync(stoppingToken);
            }

            await Task.Delay(TimeSpan.FromSeconds(options.PollIntervalSeconds), stoppingToken);
        }
    }

    private async Task ExpireEventsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetService<EventQualityService>();
        if (service is null)
        {
            return;
        }

        try
        {
            var now = DateTimeOffset.UtcNow;
            await service.ExpireEventsAsync(now, cancellationToken);
            await service.MarkStaleOccurrencesAsync(now, TimeSpan.FromDays(14), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Event lifecycle refresh failed. ErrorType: {ErrorType}",
                exception.GetType().Name);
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
        var scheduled = options.PilotOnly
            ? sources.Where(source => options.PilotSources.ContainsKey(source.Id.ToString("D")))
            : sources;
        await Parallel.ForEachAsync(
            scheduled,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = options.MaxConcurrency,
                CancellationToken = cancellationToken
            },
            async (source, token) =>
            {
                await using var runScope = scopeFactory.CreateAsyncScope();
                var pipeline = runScope.ServiceProvider.GetRequiredService<IngestionPipeline>();
                var started = Stopwatch.GetTimestamp();
                var outcome = "error";
                try
                {
                    var result = await pipeline.RunAsync(source, DateTimeOffset.UtcNow, token);
                    outcome = result.Status;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    outcome = "cancelled";
                    throw;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        "Scheduled source run failed. Source: {SourceId}; ErrorType: {ErrorType}",
                        source.Id,
                        exception.GetType().Name);
                }
                finally
                {
                    var tag = new KeyValuePair<string, object?>("outcome", outcome);
                    IngestionMetrics.Runs.Add(1, tag);
                    IngestionMetrics.RunDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, tag);
                }
            });
    }
}
