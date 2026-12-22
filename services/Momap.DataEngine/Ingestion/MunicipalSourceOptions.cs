namespace Momap.DataEngine.Ingestion;

public sealed class MunicipalSourceOptions
{
    public SourceRights Rights { get; set; } = new();
    public string AllowedPathPrefix { get; set; } = "/";
    public string? SitemapPath { get; set; }
    public string EventSelector { get; set; } = string.Empty;
    public string TitleSelector { get; set; } = string.Empty;
    public string StartSelector { get; set; } = string.Empty;
    public string? EndSelector { get; set; }
    public string? LinkSelector { get; set; }
    public string? VenueSelector { get; set; }
    public string? DescriptionSelector { get; set; }
    public string? GeographicSelector { get; set; }
    public string? NextPageSelector { get; set; }
    public bool BudapestLocalTime { get; set; }
    public int ScheduleIntervalMinutes { get; set; } = 60;
    public int MaximumDocuments { get; set; } = 4;
    public int MinimumRequestIntervalMilliseconds { get; set; } = 1000;

    internal bool IsValid() =>
        IsAbsolutePath(AllowedPathPrefix) &&
        (SitemapPath is null || IsAbsolutePath(SitemapPath)) &&
        ScheduleIntervalMinutes is >= 60 and <= 1440 &&
        MaximumDocuments is >= 1 and <= 12 &&
        MinimumRequestIntervalMilliseconds is >= 100 and <= 60_000 &&
        HasSelector(EventSelector) && HasSelector(TitleSelector) && HasSelector(StartSelector) &&
        new[] { EndSelector, LinkSelector, VenueSelector, DescriptionSelector, GeographicSelector, NextPageSelector }
            .All(value => value is null || HasSelector(value));

    private static bool IsAbsolutePath(string value) =>
        value.StartsWith('/') && !value.StartsWith("//", StringComparison.Ordinal) &&
        !value.Contains('\\') && !value.Contains('#') && !value.Contains('?');

    private static bool HasSelector(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 200;
}
