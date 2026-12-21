using System.Text.Json;

namespace Momap.Infrastructure.Persistence.Entities;

public sealed class ReviewQueueItem
{
    public Guid Id { get; set; }
    public string EntityKind { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public JsonDocument ReasonCodes { get; set; } = JsonDocument.Parse("[]");
    public int Priority { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid? ReviewerId { get; set; }
    public string? Decision { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityKind { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string? BeforeHash { get; set; }
    public string? AfterHash { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string? IpHash { get; set; }
}
