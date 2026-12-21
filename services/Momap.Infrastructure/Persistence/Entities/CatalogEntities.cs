using NetTopologySuite.Geometries;

namespace Momap.Infrastructure.Persistence.Entities;

public sealed class Poi
{
    public Guid Id { get; set; }
    public string CountyId { get; set; } = string.Empty;
    public Guid? SettlementId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public Point Location { get; set; } = null!;
    public string? Description { get; set; }
    public decimal SourceQuality { get; set; }
    public string LifecycleStatus { get; set; } = "draft";
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class PoiSource
{
    public Guid Id { get; set; }
    public Guid PoiId { get; set; }
    public Guid SourceId { get; set; }
    public string? ExternalId { get; set; }
    public string? Url { get; set; }
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public string LicenseRef { get; set; } = string.Empty;
}
