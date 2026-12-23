using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public sealed class IngestionPipeline(
    SourcePolicy policy,
    ISourcePayloadFetcher fetcher,
    ISourceAdapterRegistry adapters,
    IRawPayloadStore rawPayloadStore,
    IIngestionStore store,
    ILogger<IngestionPipeline> logger,
    MunicipalAcquisition? municipal = null,
    ISourceRunGate? sourceRunGate = null)
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> HostLocks =
        new(StringComparer.OrdinalIgnoreCase);

    public async Task<PipelineResult> RunAsync(
        DataSource source,
        DateTimeOffset scheduledAt,
        CancellationToken cancellationToken)
    {
        var decision = policy.Evaluate(source);
        if (!decision.Allowed)
        {
            return new PipelineResult("skipped", 0, 0, 0, 0, 0, decision.Code);
        }

        await using var sourceLease = sourceRunGate is null
            ? null : await sourceRunGate.TryAcquireAsync(source.Id, cancellationToken);
        if (sourceRunGate is not null && sourceLease is null)
        {
            return new PipelineResult("skipped", 0, 0, 0, 0, 0, "source_run_in_progress");
        }

        if (!await store.IsWithinBudgetAsync(source, scheduledAt, cancellationToken))
        {
            return new PipelineResult("blocked", 0, 0, 0, 0, 0, "source_budget_exhausted");
        }

        var idempotencyKey = CreateIdempotencyKey(source, scheduledAt, municipal?.ScheduleIntervalFor(source));
        var run = new ScrapeRun
        {
            Id = Guid.NewGuid(),
            SourceId = source.Id,
            StartedAt = scheduledAt,
            Status = "running",
            CorrelationId = Guid.NewGuid().ToString("N"),
            IdempotencyKey = idempotencyKey
        };
        if (!await store.TryStartRunAsync(run, cancellationToken))
        {
            return new PipelineResult("duplicate", 0, 0, 0, 0, 0);
        }

        var fetched = 0;
        var parsedCount = 0;
        var accepted = 0;
        var quarantined = 0;
        var deduped = 0;
        try
        {
            var origin = new Uri(source.OriginUrl, UriKind.Absolute);
            var hostLock = HostLocks.GetOrAdd(origin.IdnHost, static _ => new SemaphoreSlim(1, 1));
            await hostLock.WaitAsync(cancellationToken);
            IReadOnlyList<MunicipalAcquisition.Page>? pages;
            SourcePayload? singlePayload = null;
            try
            {
                pages = municipal is null ? null : await municipal.FetchAsync(source, cancellationToken);
                if (pages is null)
                {
                    singlePayload = await fetcher.FetchAsync(source, cancellationToken);
                }
            }
            finally
            {
                hostLock.Release();
            }

            var payloads = pages?.Select(page => page.Payload) ??
                new[] { singlePayload ?? throw new InvalidOperationException("The source returned no payload.") };
            fetched = payloads.Sum(payload => payload.RequestCount);
            foreach (var (payload, index) in payloads.Select((payload, index) => (payload, index)))
            {
                var hash = LocalRawPayloadStore.Sha256(payload.Content);
                var objectKey = await rawPayloadStore.PutAsync(hash, payload.Content, cancellationToken);
                await store.AddRawImportAsync(new RawImport
                {
                    Id = Guid.NewGuid(),
                    RunId = run.Id,
                    SourceId = source.Id,
                    Sha256 = hash,
                    ObjectKey = objectKey,
                    FetchedAt = scheduledAt,
                    ParseStatus = "stored"
                }, cancellationToken);

                var candidates = pages is null
                    ? adapters.Get(source.AdapterType).Parse(payload.Content, payload.FinalUri)
                    : pages[index].Events;
                parsedCount += candidates.Count;
                foreach (var candidate in candidates)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var normalized = EventNormalizer.Normalize(candidate);
                    if (normalized.ReasonCodes.Count == 0)
                    {
                        var alreadyStaged = await store.HasFingerprintAsync(normalized.Fingerprint, cancellationToken);
                        if (alreadyStaged ||
                            !await store.TryAddStagingRecordAsync(
                                EventNormalizer.ToStagingRecord(run.Id, normalized),
                                cancellationToken))
                        {
                            deduped++;
                        }
                        else
                        {
                            accepted++;
                        }
                    }
                    else
                    {
                        await store.TryAddStagingRecordAsync(
                            EventNormalizer.ToStagingRecord(run.Id, normalized),
                            cancellationToken);
                        quarantined++;
                    }
                }
            }

            run.Status = "completed";
            run.CompletedAt = DateTimeOffset.UtcNow;
            run.Fetched = fetched;
            run.Parsed = parsedCount;
            run.Accepted = accepted;
            run.Quarantined = quarantined;
            run.Deduped = deduped;
            await store.CompleteRunAsync(run, cancellationToken);
            logger.LogInformation(
                "Ingestion run completed. Source: {SourceId}; Run: {RunId}; Fetched: {Fetched}; Parsed: {Parsed}; Accepted: {Accepted}; Quarantined: {Quarantined}; Deduped: {Deduped}",
                source.Id,
                run.Id,
                fetched,
                parsedCount,
                accepted,
                quarantined,
                deduped);
            return new PipelineResult(run.Status, fetched, parsedCount, accepted, quarantined, deduped);
        }
        catch (SourceFetchException exception)
        {
            return await FailRunAsync(run, exception.Code, Math.Max(fetched, exception.Attempts), parsedCount,
                accepted, quarantined, deduped, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            run.Status = "cancelled";
            run.ErrorCode = "cancelled";
            run.CompletedAt = DateTimeOffset.UtcNow;
            await store.CompleteRunAsync(run, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            var errorCode = exception is System.Text.Json.JsonException or System.Xml.XmlException or AngleSharp.Dom.DomException
                ? "payload_parse_failed"
                : "ingestion_failed";
            logger.LogError(
                "Ingestion run failed. Source: {SourceId}; Run: {RunId}; ErrorCode: {ErrorCode}; ErrorType: {ErrorType}",
                source.Id,
                run.Id,
                errorCode,
                exception.GetType().Name);
            return await FailRunAsync(run, errorCode, fetched, parsedCount, accepted, quarantined, deduped, cancellationToken);
        }
    }

    private async Task<PipelineResult> FailRunAsync(
        ScrapeRun run,
        string errorCode,
        int fetched,
        int parsed,
        int accepted,
        int quarantined,
        int deduped,
        CancellationToken cancellationToken)
    {
        run.Status = "failed";
        run.ErrorCode = errorCode;
        run.CompletedAt = DateTimeOffset.UtcNow;
        run.Fetched = fetched;
        run.Parsed = parsed;
        run.Accepted = accepted;
        run.Quarantined = quarantined;
        run.Deduped = deduped;
        await store.CompleteRunAsync(run, cancellationToken);
        logger.LogWarning(
            "Ingestion run failed. Source: {SourceId}; Run: {RunId}; ErrorCode: {ErrorCode}",
            run.SourceId,
            run.Id,
            errorCode);
        return new PipelineResult(run.Status, fetched, parsed, accepted, quarantined, deduped, errorCode);
    }

    private static string CreateIdempotencyKey(DataSource source, DateTimeOffset scheduledAt, int? intervalMinutes)
    {
        var scheduleKey = intervalMinutes is { } interval
            ? FormattableString.Invariant($"municipal:{interval}:{scheduledAt.UtcTicks / TimeSpan.FromMinutes(interval).Ticks}")
            : scheduledAt.ToUniversalTime().ToString("yyyyMMddHH", CultureInfo.InvariantCulture);
        var config = $"{source.OriginUrl}|{source.AdapterType}|{source.AccessMethod}|{source.RequestBudget}|{source.MonthlyCostCap}";
        var configVersion = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(config)));
        var input = $"{source.Id:N}|{scheduleKey}|{configVersion}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
    }
}
