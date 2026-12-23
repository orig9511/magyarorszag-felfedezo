using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public sealed record SourcePayload(
    byte[] Content,
    string ContentType,
    Uri FinalUri,
    int RequestCount)
{
    public bool RepresentationUnchanged { get; init; }
}

public sealed record ParsedEvent(
    string? ExternalId,
    string? Title,
    string? Description,
    string? Url,
    string? StartsAt,
    string? EndsAt,
    string? VenueName,
    double? Longitude,
    double? Latitude,
    IReadOnlyList<string>? ParseErrors = null);

public sealed record NormalizedEvent(
    string? ExternalId,
    string Title,
    string NormalizedTitle,
    string? Description,
    string? Url,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? VenueName,
    double? Longitude,
    double? Latitude,
    decimal QualityScore,
    string Fingerprint,
    IReadOnlyList<string> ReasonCodes);

public sealed record PipelineResult(
    string Status,
    int Fetched,
    int Parsed,
    int Accepted,
    int Quarantined,
    int Deduped,
    string? ErrorCode = null);

public interface IEventSourceAdapter
{
    string AdapterType { get; }
    IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload, Uri sourceUri);
}

public interface ISourceAdapterRegistry
{
    IEventSourceAdapter Get(string adapterType);
}

public interface ISourcePayloadFetcher
{
    Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken);
}

public interface IFirecrawlAdapter : ISourcePayloadFetcher
{
}

public interface IPlaywrightAdapter : ISourcePayloadFetcher
{
}

public interface IRawPayloadStore
{
    Task<string> PutAsync(string sha256, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);
}

public interface IIngestionStore
{
    Task<IReadOnlyList<DataSource>> GetEligibleSourcesAsync(CancellationToken cancellationToken);
    Task<bool> IsWithinBudgetAsync(DataSource source, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> TryStartRunAsync(ScrapeRun run, CancellationToken cancellationToken);
    Task AddRawImportAsync(RawImport rawImport, CancellationToken cancellationToken);
    Task<bool> HasFingerprintAsync(string fingerprint, CancellationToken cancellationToken);
    Task<bool> TryAddStagingRecordAsync(StagingRecord stagingRecord, CancellationToken cancellationToken);
    Task CompleteRunAsync(ScrapeRun run, CancellationToken cancellationToken);
}

public interface ISourceRunGate
{
    Task<IAsyncDisposable?> TryAcquireAsync(Guid sourceId, CancellationToken cancellationToken);
}
