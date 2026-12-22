using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Momap.DataEngine.Ingestion;

public sealed class SourceAdapterRegistry : ISourceAdapterRegistry
{
    private readonly Dictionary<string, IEventSourceAdapter> adapters;

    public SourceAdapterRegistry(IEnumerable<IEventSourceAdapter> adapters)
    {
        this.adapters = adapters.ToDictionary(adapter => adapter.AdapterType, StringComparer.OrdinalIgnoreCase);
    }

    public IEventSourceAdapter Get(string adapterType) =>
        adapters.TryGetValue(adapterType, out var adapter)
            ? adapter
            : throw new NotSupportedException("The configured source adapter is not supported.");
}

public sealed class ApiJsonAdapter : IEventSourceAdapter
{
    public string AdapterType => "api";

    public IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload, Uri sourceUri) =>
        JsonEventParser.Parse(payload);
}

public sealed class JsonLdAdapter : IEventSourceAdapter
{
    public string AdapterType => "jsonld";

    public IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload, Uri sourceUri) =>
        JsonEventParser.Parse(payload);
}

public sealed class HtmlJsonLdAdapter : IEventSourceAdapter
{
    private static readonly Regex JsonLdScript = new(
        """<script\b(?=[^>]*\btype\s*=\s*["']application/ld\+json["'])[^>]*>(?<json>.*?)</script\s*>""",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    public string AdapterType => "html";

    public IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload, Uri sourceUri)
    {
        var html = Encoding.UTF8.GetString(payload.Span);
        var events = new List<ParsedEvent>();
        foreach (Match match in JsonLdScript.Matches(html))
        {
            events.AddRange(JsonEventParser.Parse(Encoding.UTF8.GetBytes(WebUtility.HtmlDecode(match.Groups["json"].Value))));
            if (events.Count >= JsonEventParser.MaximumItems)
            {
                return events.Take(JsonEventParser.MaximumItems).ToArray();
            }
        }

        return events;
    }
}

public sealed class RssAdapter : IEventSourceAdapter
{
    private static readonly XNamespace GeoRss = "http://www.georss.org/georss";
    private static readonly XNamespace Wgs84 = "http://www.w3.org/2003/01/geo/wgs84_pos#";

    public string AdapterType => "rss";

    public IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload, Uri sourceUri)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 1_000_000,
            MaxCharactersFromEntities = 0
        };
        using var stream = new MemoryStream(payload.ToArray(), writable: false);
        using var reader = XmlReader.Create(stream, settings);
        var document = XDocument.Load(reader);
        return document.Descendants()
            .Where(element => element.Name.LocalName is "item" or "entry")
            .Take(JsonEventParser.MaximumItems)
            .Select(item => ParseItem(item, sourceUri))
            .ToArray();
    }

    private static ParsedEvent ParseItem(XElement item, Uri sourceUri)
    {
        var point = item.Element(GeoRss + "point")?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var latitude = Coordinate(point is { Length: 2 } ? point[0] : item.Element(Wgs84 + "lat")?.Value);
        var longitude = Coordinate(point is { Length: 2 } ? point[1] : item.Element(Wgs84 + "long")?.Value);
        var link = item.Elements().FirstOrDefault(element => element.Name.LocalName == "link" &&
            ((string?)element.Attribute("rel") is null or "alternate"));
        var href = (string?)link?.Attribute("href") ?? link?.Value.Trim() ?? Value(item, "url");

        return new ParsedEvent(
            Value(item, "guid", "id"),
            Value(item, "title", "name"),
            Value(item, "description", "summary", "content"),
            ResolveUrl(href, sourceUri),
            Value(item, "startDate", "start", "dtstart"),
            Value(item, "endDate", "end", "dtend"),
            Value(item, "location", "venue"),
            longitude,
            latitude);
    }

    private static double? Coordinate(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var coordinate)
            ? coordinate : null;

    private static string? Value(XElement element, params string[] names) =>
        element.Elements()
            .FirstOrDefault(child => names.Contains(child.Name.LocalName, StringComparer.OrdinalIgnoreCase))
            ?.Value
            .Trim();

    internal static string? ResolveUrl(string? value, Uri sourceUri) =>
        !string.IsNullOrWhiteSpace(value) && Uri.TryCreate(sourceUri, value, out var result) &&
            result.Scheme is "http" or "https" && result.UserInfo.Length == 0
            ? result.AbsoluteUri
            : null;
}

public sealed class IcsAdapter : IEventSourceAdapter
{
    public string AdapterType => "ics";

    public IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload, Uri sourceUri)
    {
        var lines = UnfoldLines(Encoding.UTF8.GetString(payload.Span));
        var events = new List<ParsedEvent>();
        Dictionary<string, string>? properties = null;
        var parseErrors = new List<string>();
        var calendarCancelled = IsCancellationCalendar(lines);
        var nestedComponentDepth = 0;

        foreach (var line in lines)
        {
            if (properties is not null && line.StartsWith("BEGIN:", StringComparison.OrdinalIgnoreCase))
            {
                nestedComponentDepth++;
                continue;
            }

            if (nestedComponentDepth > 0)
            {
                if (line.StartsWith("END:", StringComparison.OrdinalIgnoreCase))
                {
                    nestedComponentDepth--;
                }

                continue;
            }

            if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                parseErrors = [];
                continue;
            }

            if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase) && properties is not null)
            {
                var start = ParseDate(properties.GetValueOrDefault("DTSTART"), out var startError);
                var end = ParseDate(properties.GetValueOrDefault("DTEND"), out var endError);
                if (startError is not null)
                {
                    parseErrors.Add(startError);
                }

                if (endError is not null)
                {
                    parseErrors.Add(endError);
                }

                var location = properties.GetValueOrDefault("GEO");
                var coordinates = ParseCoordinates(location);
                if (calendarCancelled || string.Equals(properties.GetValueOrDefault("STATUS"), "CANCELLED", StringComparison.OrdinalIgnoreCase))
                {
                    parseErrors.Add("source_cancellation_requires_review");
                }

                var candidate = new ParsedEvent(
                    properties.GetValueOrDefault("UID"),
                    properties.GetValueOrDefault("SUMMARY"),
                    properties.GetValueOrDefault("DESCRIPTION"),
                    RssAdapter.ResolveUrl(properties.GetValueOrDefault("URL"), sourceUri),
                    start,
                    end,
                    properties.GetValueOrDefault("LOCATION"),
                    coordinates.Longitude,
                    coordinates.Latitude,
                    parseErrors);
                AddOccurrences(events, candidate, properties);
                properties = null;
                if (events.Count == JsonEventParser.MaximumItems)
                {
                    break;
                }

                continue;
            }

            if (properties is null)
            {
                continue;
            }

            var colon = line.IndexOf(':');
            if (colon < 1)
            {
                continue;
            }

            var nameAndParameters = line[..colon].Split(';');
            var value = Unescape(line[(colon + 1)..]);
            var name = nameAndParameters[0].ToUpperInvariant();
            if (name is "DTSTART" or "DTEND")
            {
                var timeZone = nameAndParameters
                    .Skip(1)
                    .FirstOrDefault(parameter => parameter.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase))
                    ?.Split('=', 2)[1];
                properties[name] = timeZone is null ? value : $"{value}|{timeZone}";
            }
            else
            {
                properties[name] = value;
            }
        }

        return events;
    }

    private static bool IsCancellationCalendar(IEnumerable<string> lines)
    {
        var depth = 0;
        foreach (var line in lines)
        {
            if (line.StartsWith("BEGIN:", StringComparison.OrdinalIgnoreCase))
            {
                depth++;
            }
            else if (line.StartsWith("END:", StringComparison.OrdinalIgnoreCase))
            {
                depth--;
            }
            else if (depth == 1 && line.Equals("METHOD:CANCEL", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void AddOccurrences(
        List<ParsedEvent> events, ParsedEvent candidate, Dictionary<string, string> properties)
    {
        if (properties.ContainsKey("RECURRENCE-ID") || properties.ContainsKey("RDATE") ||
            properties.ContainsKey("EXDATE") || properties.ContainsKey("EXRULE") || properties.ContainsKey("DURATION"))
        {
            events.Add(WithError(candidate, "unsupported_calendar_occurrence_rule"));
            return;
        }

        if (!properties.TryGetValue("RRULE", out var recurrence) || candidate.ParseErrors is { Count: > 0 })
        {
            events.Add(candidate);
            return;
        }

        if (!TryReadRecurrence(recurrence, out var count, out var intervalDays) ||
            candidate.StartsAt is null || string.IsNullOrWhiteSpace(candidate.ExternalId))
        {
            events.Add(WithError(candidate, "unsupported_calendar_occurrence_rule"));
            return;
        }

        events.Add(candidate);
        for (var index = 1; index < count && events.Count < JsonEventParser.MaximumItems; index++)
        {
            var days = index * intervalDays;
            var start = ShiftDate(properties["DTSTART"], days, out var startError);
            var end = ShiftDate(properties.GetValueOrDefault("DTEND"), days, out var endError);
            var instanceKey = start is null
                ? days.ToString(CultureInfo.InvariantCulture)
                : DateTimeOffset.Parse(start, CultureInfo.InvariantCulture).ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{candidate.ExternalId}\0{instanceKey}")));
            var occurrence = candidate with { ExternalId = $"ics-instance:{hash}", StartsAt = start, EndsAt = end };
            var error = startError ?? endError;
            events.Add(error is null ? occurrence : WithError(occurrence, error));
        }
    }

    private static ParsedEvent WithError(ParsedEvent candidate, string reason) =>
        candidate with { ParseErrors = [.. (candidate.ParseErrors ?? []), reason] };

    private static bool TryReadRecurrence(string value, out int count, out int intervalDays)
    {
        count = 0;
        intervalDays = 0;
        var parts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in value.Split(';'))
        {
            var fields = part.Split('=', 2);
            if (fields.Length != 2 || !parts.TryAdd(fields[0], fields[1]))
            {
                return false;
            }
        }

        if (parts.Keys.Any(key => key.ToUpperInvariant() is not ("FREQ" or "INTERVAL" or "COUNT")) ||
            !int.TryParse(parts.GetValueOrDefault("COUNT"), NumberStyles.None, CultureInfo.InvariantCulture, out count) ||
            count is < 1 or > 32 ||
            !int.TryParse(parts.GetValueOrDefault("INTERVAL", "1"), NumberStyles.None, CultureInfo.InvariantCulture, out var interval) ||
            interval is < 1 or > 52)
        {
            return false;
        }

        intervalDays = parts.GetValueOrDefault("FREQ")?.ToUpperInvariant() switch
        {
            "DAILY" => interval,
            "WEEKLY" => interval * 7,
            _ => 0
        };
        return intervalDays != 0 && (count - 1) * intervalDays <= 366;
    }

    private static string? ShiftDate(string? value, int days, out string? error)
    {
        error = null;
        if (value is null)
        {
            return null;
        }

        var separator = value.IndexOf('|');
        var dateText = separator >= 0 ? value[..separator] : value;
        var zone = separator >= 0 ? value[separator..] : string.Empty;
        var utc = dateText.EndsWith('Z');
        var formats = utc
            ? new[] { "yyyyMMdd'T'HHmmss'Z'", "yyyyMMdd'T'HHmm'Z'" }
            : new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm" };
        if (!DateTime.TryParseExact(dateText, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            (DateTime.MaxValue - date).TotalDays < days)
        {
            error = "invalid_recurrence_date";
            return null;
        }

        var shifted = date.AddDays(days).ToString(formats[0], CultureInfo.InvariantCulture);
        return ParseDate(shifted + zone, out error);
    }

    private static IEnumerable<string> UnfoldLines(string input)
    {
        var logicalLines = new List<string>();
        foreach (var line in input.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            if (line.Length > 0 && line[0] is ' ' or '\t' && logicalLines.Count > 0)
            {
                logicalLines[^1] += line[1..];
            }
            else
            {
                logicalLines.Add(line);
            }
        }

        return logicalLines;
    }

    private static string? ParseDate(string? value, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var parts = value.Split('|', 2);
        var rawValue = parts[0];
        if (DateTimeOffset.TryParseExact(
                rawValue,
                ["yyyyMMdd'T'HHmmss'Z'", "yyyyMMdd'T'HHmm'Z'"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var utc))
        {
            return utc.ToString("O", CultureInfo.InvariantCulture);
        }

        if (parts.Length != 2 || !DateTime.TryParseExact(
                rawValue,
                ["yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localTime))
        {
            error = "invalid_event_time";
            return null;
        }

        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(parts[1]);
            if (zone.IsInvalidTime(localTime))
            {
                error = "invalid_local_time";
                return null;
            }

            var offset = zone.IsAmbiguousTime(localTime)
                ? zone.GetAmbiguousTimeOffsets(localTime).Min()
                : zone.GetUtcOffset(localTime);
            return new DateTimeOffset(DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified), offset)
                .ToString("O", CultureInfo.InvariantCulture);
        }
        catch (TimeZoneNotFoundException)
        {
            error = "invalid_time_zone";
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            error = "invalid_time_zone";
            return null;
        }
    }

    private static (double? Longitude, double? Latitude) ParseCoordinates(string? value)
    {
        var parts = value?.Split(';');
        return parts is { Length: 2 } &&
            double.TryParse(parts[0], CultureInfo.InvariantCulture, out var latitude) &&
            double.TryParse(parts[1], CultureInfo.InvariantCulture, out var longitude)
                ? (longitude, latitude)
                : (null, null);
    }

    private static string Unescape(string value) =>
        value.Replace("\\n", "\n", StringComparison.OrdinalIgnoreCase)
            .Replace("\\,", ",", StringComparison.Ordinal)
            .Replace("\\;", ";", StringComparison.Ordinal)
            .Replace("\\\\", "\\", StringComparison.Ordinal);
}

internal static class JsonEventParser
{
    internal const int MaximumItems = 1000;

    internal static IReadOnlyList<ParsedEvent> Parse(ReadOnlyMemory<byte> payload)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        var candidates = root.ValueKind switch
        {
            JsonValueKind.Array => root.EnumerateArray().ToArray(),
            JsonValueKind.Object when TryProperty(root, "@graph", out var graph) && graph.ValueKind == JsonValueKind.Array =>
                graph.EnumerateArray().ToArray(),
            JsonValueKind.Object => [root],
            _ => []
        };

        return candidates.Take(MaximumItems).Select(ParseEvent).ToArray();
    }

    private static ParsedEvent ParseEvent(JsonElement element)
    {
        var location = Property(element, "location");
        var geo = Property(location, "geo");
        var address = Property(location, "address");
        return new ParsedEvent(
            Text(element, "externalId", "id", "@id"),
            Text(element, "title", "name"),
            Text(element, "description"),
            Text(element, "url"),
            Text(element, "startDate", "startsAt", "start"),
            Text(element, "endDate", "endsAt", "end"),
            Text(location, "name") ?? Text(address, "streetAddress", "addressLocality"),
            Number(geo, "longitude") ?? Number(element, "longitude"),
            Number(geo, "latitude") ?? Number(element, "latitude"),
            ReviewReasons(Text(element, "eventStatus")));
    }

    private static IReadOnlyList<string>? ReviewReasons(string? status)
    {
        var schemaValue = status?.Split('/')[^1];
        return schemaValue switch
        {
            "EventCancelled" => ["source_cancellation_requires_review"],
            "EventPostponed" or "EventRescheduled" => ["source_schedule_change_requires_review"],
            _ => null
        };
    }

    private static JsonElement Property(JsonElement element, string name) =>
        TryProperty(element, name, out var value) ? value : default;

    private static string? Text(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryProperty(element, name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    private static double? Number(JsonElement element, string name) =>
        TryProperty(element, name, out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetDouble(out var number)
            ? number
            : null;

    private static bool TryProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
