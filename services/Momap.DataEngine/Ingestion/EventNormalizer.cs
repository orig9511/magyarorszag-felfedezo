using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public static partial class EventNormalizer
{
    private static readonly Regex ExplicitOffset = new(
        """(?:Z|[+-]\d{2}:\d{2})$""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    public static NormalizedEvent Normalize(ParsedEvent parsed)
    {
        var reasons = parsed.ParseErrors?.ToList() ?? [];
        var title = parsed.Title?.Trim() ?? string.Empty;
        if (title.Length is 0 or > 300)
        {
            reasons.Add("invalid_title");
        }

        var normalizedTitle = CollapseWhitespace(title.Normalize(NormalizationForm.FormKC).ToLowerInvariant());
        var startsAt = ParseOffsetTime(parsed.StartsAt);
        if (startsAt is null)
        {
            reasons.Add("invalid_or_missing_start_time");
        }

        var endsAt = parsed.EndsAt is null ? null : ParseOffsetTime(parsed.EndsAt);
        if (parsed.EndsAt is not null && endsAt is null)
        {
            reasons.Add("invalid_end_time");
        }
        else if (startsAt is not null && endsAt < startsAt)
        {
            reasons.Add("end_before_start");
        }

        var url = NormalizeUrl(parsed.Url);
        if (!string.IsNullOrWhiteSpace(parsed.Url) && url is null)
        {
            reasons.Add("invalid_event_url");
        }

        var coordinatesValid = parsed.Longitude is >= -180 and <= 180 &&
            parsed.Latitude is >= -90 and <= 90;
        if (!coordinatesValid)
        {
            reasons.Add("missing_or_invalid_location");
        }

        var venue = parsed.VenueName?.Trim();
        if (string.IsNullOrWhiteSpace(venue))
        {
            reasons.Add("missing_venue");
        }

        var quality = (title.Length is > 0 and <= 300 ? 0.35m : 0m) +
            (startsAt is not null ? 0.3m : 0m) +
            (coordinatesValid ? 0.25m : 0m) +
            (!string.IsNullOrWhiteSpace(venue) ? 0.1m : 0m);
        var normalizedVenue = string.IsNullOrWhiteSpace(venue)
            ? "no-venue"
            : CollapseWhitespace(venue.Normalize(NormalizationForm.FormKC).ToLowerInvariant());
        var normalizedCoordinates = coordinatesValid
            ? $"{parsed.Longitude!.Value.ToString("R", CultureInfo.InvariantCulture)}|{parsed.Latitude!.Value.ToString("R", CultureInfo.InvariantCulture)}"
            : "no-coordinates";
        var fingerprintInput = string.Join(
            '|',
            normalizedTitle,
            startsAt?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) ?? "invalid",
            normalizedVenue,
            normalizedCoordinates);
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintInput)))
            .ToLowerInvariant();

        return new NormalizedEvent(
            parsed.ExternalId?.Trim(),
            title.Length > 300 ? title[..300] : title,
            normalizedTitle,
            Limit(parsed.Description, 4000),
            url,
            startsAt,
            endsAt,
            venue,
            coordinatesValid ? parsed.Longitude : null,
            coordinatesValid ? parsed.Latitude : null,
            quality,
            fingerprint,
            reasons.Distinct(StringComparer.Ordinal).ToArray());
    }

    public static StagingRecord ToStagingRecord(Guid runId, NormalizedEvent item) =>
        new()
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            RecordType = "event",
            NormalizedJson = JsonDocument.Parse(JsonSerializer.Serialize(item)),
            Fingerprint = item.Fingerprint,
            QualityScore = item.QualityScore,
            Status = item.ReasonCodes.Count == 0 ? "pending" : "quarantined",
            ReasonCodes = JsonDocument.Parse(JsonSerializer.Serialize(item.ReasonCodes))
        };

    private static DateTimeOffset? ParseOffsetTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !ExplicitOffset.IsMatch(value.Trim()))
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var parsed)
            ? parsed
            : null;
    }

    private static string? NormalizeUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0
            ? uri.AbsoluteUri
            : null;

    private static string CollapseWhitespace(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? Limit(string? value, int maximumLength)
    {
        var trimmed = value?.Trim();
        return trimmed is null ? null : trimmed[..Math.Min(trimmed.Length, maximumLength)];
    }
}
