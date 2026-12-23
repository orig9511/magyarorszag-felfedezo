using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public sealed class MunicipalAcquisition(SafeSourcePayloadFetcher fetcher, DataEngineOptions options)
{
    internal sealed record Page(SourcePayload Payload, IReadOnlyList<ParsedEvent> Events);

    internal int? ScheduleIntervalFor(DataSource source) =>
        ProfileFor(source)?.ScheduleIntervalMinutes;

    private MunicipalSourceOptions? ProfileFor(DataSource source) =>
        source.AdapterType.Equals("html", StringComparison.OrdinalIgnoreCase) &&
        options.MunicipalSources.TryGetValue(source.Id.ToString("D"), out var profile)
            ? profile : null;

    internal async Task<IReadOnlyList<Page>?> FetchAsync(DataSource source, CancellationToken cancellationToken)
    {
        if (ProfileFor(source) is not { } profile)
        {
            return null;
        }

        if (!profile.Rights.AllowsAcquisitionAndPublicationReview())
        {
            throw new SourceFetchException("municipal_rights_not_approved");
        }

        if (!Uri.TryCreate(source.OriginUrl, UriKind.Absolute, out var origin))
        {
            throw new SourceFetchException("invalid_source_url");
        }

        var pathPrefix = new Uri(origin, profile.AllowedPathPrefix).AbsolutePath.TrimEnd('/');
        var sitemap = profile.SitemapPath is null ? null : new Uri(origin, profile.SitemapPath);
        var visited = new HashSet<Uri>();
        var scheduled = new HashSet<Uri>();
        var pending = new Queue<(Uri Uri, bool Sitemap)>();
        var pages = new List<Page>();
        var documentLimit = Math.Min(source.RequestBudget, profile.MaximumDocuments);
        var requestLimit = Math.Min(source.RequestBudget, profile.MaximumDocuments * 2);
        var requestCount = 0;
        var totalBytes = 0L;
        var totalEvents = 0;
        long? lastRequest = null;

        bool InScope(Uri uri) =>
            uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
            uri.IdnHost.Equals(origin.IdnHost, StringComparison.OrdinalIgnoreCase) &&
            uri.Port == origin.Port &&
            !uri.AbsolutePath.Contains("%2F", StringComparison.OrdinalIgnoreCase) &&
            !uri.AbsolutePath.Contains("%5C", StringComparison.OrdinalIgnoreCase) &&
            !uri.AbsolutePath.Contains("%25", StringComparison.OrdinalIgnoreCase) &&
            (uri == sitemap || uri.AbsolutePath.Equals(pathPrefix, StringComparison.Ordinal) ||
                uri.AbsolutePath.StartsWith(pathPrefix + "/", StringComparison.Ordinal));

        void Enqueue(Uri? uri, bool isSitemap)
        {
            if (uri is not null && InScope(uri) && scheduled.Count < documentLimit &&
                scheduled.Add(uri))
            {
                pending.Enqueue((uri, isSitemap));
            }
        }

        async Task BeforeSendAsync(CancellationToken token)
        {
            if (requestCount >= requestLimit)
            {
                throw new SourceFetchException("municipal_request_limit");
            }

            if (lastRequest is { } timestamp)
            {
                var delay = TimeSpan.FromMilliseconds(profile.MinimumRequestIntervalMilliseconds) -
                    Stopwatch.GetElapsedTime(timestamp);
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, token);
                }
            }

            lastRequest = Stopwatch.GetTimestamp();
            requestCount++;
        }

        Enqueue(origin, false);
        Enqueue(sitemap, true);
        if (pending.Count == 0)
        {
            throw new SourceFetchException("municipal_url_out_of_scope");
        }

        while (pending.TryDequeue(out var next))
        {
            if (!visited.Add(next.Uri))
            {
                continue;
            }

            SourcePayload payload;
            try
            {
                payload = await fetcher.FetchAsync(source, next.Uri, InScope, BeforeSendAsync, cancellationToken);
            }
            catch (SourceFetchException exception)
            {
                exception.Attempts = requestCount;
                throw;
            }
            visited.Add(payload.FinalUri);
            totalBytes += payload.Content.Length;
            if (totalBytes > Math.Min((long)options.MaximumPayloadBytes * 4, 8_000_000))
            {
                throw new SourceFetchException("municipal_payload_limit") { Attempts = requestCount };
            }

            if (next.Sitemap)
            {
                foreach (var link in SitemapLinks.Read(payload.Content, payload.FinalUri, profile.MaximumDocuments))
                {
                    Enqueue(link.Uri, link.IsSitemap);
                }

                pages.Add(new Page(payload, []));
                continue;
            }

            if (payload.ContentType is not ("text/html" or "application/xhtml+xml"))
            {
                throw new SourceFetchException("unexpected_municipal_content_type") { Attempts = requestCount };
            }

            var (events, nextPage) = Extract(payload, profile, JsonEventParser.MaximumItems - totalEvents);
            totalEvents += events.Count;
            pages.Add(new Page(payload, events));
            Enqueue(nextPage, false);
        }

        return pages;
    }

    internal static (IReadOnlyList<ParsedEvent> Events, Uri? NextPage) Extract(
        SourcePayload payload, MunicipalSourceOptions profile, int maximumItems)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(payload.Content));
        foreach (var node in document.QuerySelectorAll("script, style, template, noscript"))
        {
            node.Remove();
        }

        var events = document.QuerySelectorAll(profile.EventSelector).Take(maximumItems).Select(card =>
        {
            var startsAt = Read(card, profile.StartSelector, "datetime");
            var endsAt = Read(card, profile.EndSelector, "datetime");
            var geo = Select(card, profile.GeographicSelector);
            return new ParsedEvent(
                card.GetAttribute("data-event-id"),
                Read(card, profile.TitleSelector),
                Read(card, profile.DescriptionSelector),
                Link(payload.FinalUri, Select(card, profile.LinkSelector)?.GetAttribute("href"))?.AbsoluteUri,
                profile.BudapestLocalTime ? MunicipalEventTime.WithBudapestOffset(startsAt) : startsAt,
                profile.BudapestLocalTime ? MunicipalEventTime.WithBudapestOffset(endsAt) : endsAt,
                Read(card, profile.VenueSelector),
                Coordinate(geo, "data-longitude"),
                Coordinate(geo, "data-latitude"));
        }).ToArray();
        return (events, Link(payload.FinalUri, Select(document, profile.NextPageSelector)?.GetAttribute("href")));
    }

    private static IElement? Select(IParentNode node, string? selector) =>
        selector is null ? null : node.QuerySelector(selector);

    private static string? Read(IElement node, string? selector, string? attribute = null)
    {
        var element = Select(node, selector);
        return (attribute is null ? element?.TextContent : element?.GetAttribute(attribute) ?? element?.TextContent)?.Trim();
    }

    private static double? Coordinate(IElement? element, string attribute) =>
        double.TryParse(element?.GetAttribute(attribute), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number : null;

    internal static Uri? Link(Uri context, string? href)
    {
        if (string.IsNullOrWhiteSpace(href) || href.Length > 2048 ||
            !Uri.TryCreate(context, href, out var uri) || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
        {
            return null;
        }

        return new UriBuilder(uri) { Fragment = string.Empty }.Uri;
    }
}

internal static class SitemapLinks
{
    internal static IReadOnlyList<(Uri Uri, bool IsSitemap)> Read(byte[] content, Uri origin, int limit)
    {
        using var stream = new MemoryStream(content, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 8_000_000
        });
        var root = XDocument.Load(reader).Root;
        if (root is null || root.Name.LocalName is not ("sitemapindex" or "urlset"))
        {
            throw new SourceFetchException("invalid_sitemap");
        }

        var isIndex = root.Name.LocalName == "sitemapindex";
        var entryName = root.Name.Namespace + (isIndex ? "sitemap" : "url");
        return root.Elements(entryName)
            .Select(entry => MunicipalAcquisition.Link(origin, entry.Element(root.Name.Namespace + "loc")?.Value.Trim()))
            .OfType<Uri>()
            .Distinct()
            .Take(limit)
            .Select(uri => (uri, isIndex))
            .ToArray();
    }
}
