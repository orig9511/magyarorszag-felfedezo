using System.Globalization;

namespace Momap.DataEngine.Ingestion;

internal static class MunicipalEventTime
{
    private static readonly CultureInfo Hungarian = CultureInfo.GetCultureInfo("hu-HU");
    private static readonly Lazy<TimeZoneInfo> Budapest = new(() => TimeZoneInfo.FindSystemTimeZoneById("Europe/Budapest"));
    private static readonly string[] Formats =
    [
        "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd HH:mm",
        "yyyy. M. d. H:mm", "yyyy. MMMM d. H:mm"
    ];

    internal static string? WithBudapestOffset(string? value)
    {
        if (!DateTime.TryParseExact(value, Formats, Hungarian, DateTimeStyles.AllowWhiteSpaces, out var local))
        {
            return value;
        }

        var zone = Budapest.Value;
        if (zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
        {
            return value;
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToString("O", CultureInfo.InvariantCulture);
    }
}
