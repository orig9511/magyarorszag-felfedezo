using NetTopologySuite.Geometries;

namespace Momap.Infrastructure.Persistence.Entities;

public sealed class MomapEvent
{
    public Guid Id { get; set; }
    public string CanonicalTitle { get; set; } = string.Empty;
    public string NormalizedTitle { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public string? Organizer { get; set; }
    public string CanonicalStatus { get; set; } = "active";
    public string ModerationStatus { get; set; } = "pending";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class EventOccurrence
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset? EndAt { get; set; }
    public string Timezone { get; set; } = "UTC";
    public Guid? VenuePoiId { get; set; }
    public Point Location { get; set; } = null!;
    public string CountyId { get; set; } = string.Empty;
    public Guid? SettlementId { get; set; }
    public string Status { get; set; } = "scheduled";
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? SourceVerifiedAt { get; set; }
}

public sealed class EventSource
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid? OccurrenceId { get; set; }
    public Guid SourceId { get; set; }
    public string? ExternalId { get; set; }
    public string? Url { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public DateTimeOffset FirstSeen { get; set; }
    public DateTimeOffset LastSeen { get; set; }
    public decimal Confidence { get; set; }
    public string LicenseRef { get; set; } = string.Empty;
}
