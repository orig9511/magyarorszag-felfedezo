namespace Momap.Infrastructure.Persistence.Entities;

public sealed class Guide
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = "draft";
    public DateTimeOffset? PublishedAt { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class GuidePlace
{
    public Guid GuideId { get; set; }
    public Guid PoiId { get; set; }
    public int Position { get; set; }
    public string? Note { get; set; }
}

public sealed class AdPlacement
{
    public Guid Id { get; set; }
    public string PlacementKey { get; set; } = string.Empty;
    public Guid? AdvertiserOrganizationId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public string DisclosureLabel { get; set; } = string.Empty;
    public string Status { get; set; } = "draft";
}
