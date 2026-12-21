namespace Momap.Infrastructure.Persistence.Entities;

public sealed class AdministrativeImportRun
{
    public Guid Id { get; set; }
    public Guid DataSourceId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string DatasetName { get; set; } = string.Empty;
    public string LicenseName { get; set; } = string.Empty;
    public string LicenseUrl { get; set; } = string.Empty;
    public string SourceSha256 { get; set; } = string.Empty;
    public string ImporterVersion { get; set; } = string.Empty;
    public DateTimeOffset ImportedAt { get; set; }
    public string SourceCrs { get; set; } = string.Empty;
    public string TargetCrs { get; set; } = string.Empty;
    public string NamespaceFilter { get; set; } = string.Empty;
    public string GeometryOperations { get; set; } = string.Empty;
    public int InsertCount { get; set; }
    public int UpdateCount { get; set; }
    public int UnchangedCount { get; set; }
    public int DeleteCount { get; set; }
}
