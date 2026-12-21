using System.Text.Json;

namespace Momap.Infrastructure.Persistence.Entities;

public sealed class DataSource
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OriginUrl { get; set; } = string.Empty;
    public string AdapterType { get; set; } = string.Empty;
    public string AccessMethod { get; set; } = string.Empty;
    public string ApprovalStatus { get; set; } = "draft";
    public string? LegalBasis { get; set; }
    public string? LicenseUrl { get; set; }
    public string? Attribution { get; set; }
    public string? RobotsPolicy { get; set; }
    public int RequestBudget { get; set; }
    public decimal MonthlyCostCap { get; set; }
    public bool Enabled { get; set; }
    public string Owner { get; set; } = string.Empty;
    public DateTimeOffset? ReviewedAt { get; set; }
}

public sealed class ScrapeRun
{
    public Guid Id { get; set; }
    public Guid SourceId { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string Status { get; set; } = "queued";
    public string CorrelationId { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public int Fetched { get; set; }
    public int Parsed { get; set; }
    public int Accepted { get; set; }
    public int Quarantined { get; set; }
    public int Deduped { get; set; }
    public string? ErrorCode { get; set; }
    public decimal CostEstimate { get; set; }
}

public sealed class RawImport
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public Guid SourceId { get; set; }
    public string? ExternalKey { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public DateTimeOffset FetchedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string ParseStatus { get; set; } = "pending";
}

public sealed class StagingRecord
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public string RecordType { get; set; } = string.Empty;
    public JsonDocument NormalizedJson { get; set; } = JsonDocument.Parse("{}");
    public string Fingerprint { get; set; } = string.Empty;
    public decimal QualityScore { get; set; }
    public string Status { get; set; } = "pending";
    public JsonDocument ReasonCodes { get; set; } = JsonDocument.Parse("[]");
}
