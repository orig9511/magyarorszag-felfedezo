using NetTopologySuite.Geometries;

namespace Momap.Infrastructure.Persistence.Entities;

public sealed class County
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string AdminCode { get; set; } = string.Empty;
    public MultiPolygon Geometry { get; set; } = null!;
    public MultiPolygon? DisplayGeometry { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public string LicenseRef { get; set; } = string.Empty;
    public string SourceVersion { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class Settlement
{
    public Guid Id { get; set; }
    public string CountyId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public Point Centroid { get; set; } = null!;
    public string? Code { get; set; }
}
