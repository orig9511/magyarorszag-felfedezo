namespace Momap.Infrastructure.Persistence.Entities;

public sealed class SnapshotVersion
{
    public Guid Id { get; set; }
    public string Version { get; set; } = string.Empty;
    public string State { get; set; } = "building";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public string? ManifestKey { get; set; }
    public string? Checksum { get; set; }
    public long RecordCount { get; set; }
}

public sealed class SnapshotItem
{
    public Guid SnapshotId { get; set; }
    public string EntityKind { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
}
