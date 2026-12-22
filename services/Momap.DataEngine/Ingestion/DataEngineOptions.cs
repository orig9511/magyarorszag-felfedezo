namespace Momap.DataEngine.Ingestion;

public sealed class DataEngineOptions
{
    public const string SectionName = "Momap:DataEngine";

    public bool Enabled { get; set; }
    public bool NetworkFetchEnabled { get; set; }
    public bool FixtureModeEnabled { get; set; }
    public int PollIntervalSeconds { get; set; } = 60;
    public int MaxConcurrency { get; set; } = 4;
    public int MaxRetries { get; set; } = 3;
    public int RequestTimeoutSeconds { get; set; } = 15;
    public int MaximumPayloadBytes { get; set; } = 1_000_000;
    public int MaximumRedirects { get; set; } = 3;
    public string RawPayloadDirectory { get; set; } = "./data/raw-imports";
    public string SnapshotDirectory { get; set; } = "./data/snapshots";
    public string[] AllowedHosts { get; set; } = [];

    public Dictionary<string, MunicipalSourceOptions> MunicipalSources { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsValid() =>
        PollIntervalSeconds is >= 1 and <= 3600 &&
        MaxConcurrency is >= 1 and <= 32 &&
        MaxRetries is >= 0 and <= 5 &&
        RequestTimeoutSeconds is >= 1 and <= 60 &&
        MaximumPayloadBytes is >= 1 and <= 10_000_000 &&
        MaximumRedirects is >= 0 and <= 5 &&
        !string.IsNullOrWhiteSpace(RawPayloadDirectory) &&
        !string.IsNullOrWhiteSpace(SnapshotDirectory) &&
        MunicipalSources.All(entry => Guid.TryParseExact(entry.Key, "D", out var id) && id != Guid.Empty && entry.Value.IsValid());
}
