using System.Net;
using AngleSharp.Html.Parser;

namespace Momap.DataEngine.Ingestion;

public enum SourceRightStatus
{
    Pending,
    Approved,
    Denied
}

public sealed class SourceRights
{
    public SourceRightStatus Access { get; set; }
    public SourceRightStatus Extraction { get; set; }
    public SourceRightStatus Storage { get; set; }
    public SourceRightStatus Republication { get; set; }

    internal bool AllowsAcquisitionAndPublicationReview() =>
        Access == SourceRightStatus.Approved &&
        Extraction == SourceRightStatus.Approved &&
        Storage == SourceRightStatus.Approved &&
        Republication == SourceRightStatus.Approved;
}

public sealed record SourceCandidate(Uri Url, Uri EvidenceUrl, string Kind)
{
    public string Status => "pending";
    public SourceRights Rights => new();
}

public static class SourceDiscovery
{
    // Proposes candidates from a supplied document. This path has no network or registry writer.
    public static IReadOnlyList<SourceCandidate> FromSitemap(byte[] document, Uri evidenceUrl)
    {
        ValidateEvidence(document.Length, evidenceUrl);

        return SitemapLinks.Read(document, evidenceUrl, 100)
            .Where(link => IsSameOriginCandidate(link.Uri, evidenceUrl))
            .Select(link => new SourceCandidate(link.Uri, evidenceUrl, link.IsSitemap ? "sitemap" : "page"))
            .ToArray();
    }

    public static IReadOnlyList<SourceCandidate> FromHtml(ReadOnlyMemory<byte> document, Uri evidenceUrl)
    {
        ValidateEvidence(document.Length, evidenceUrl);
        using var html = new HtmlParser().ParseDocument(System.Text.Encoding.UTF8.GetString(document.Span));
        var candidates = new List<SourceCandidate>
        {
            new(evidenceUrl, evidenceUrl,
                html.QuerySelector("script[type='application/ld+json']") is null ? "page" : "jsonld")
        };
        foreach (var link in html.QuerySelectorAll("link[rel]"))
        {
            var relation = link.GetAttribute("rel")!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var type = link.GetAttribute("type")?.Split(';')[0].Trim().ToLowerInvariant();
            var kind = type switch
            {
                "application/rss+xml" => "rss",
                "application/atom+xml" => "atom",
                "text/calendar" => "ics",
                _ => null
            };

            if (relation.Contains("alternate", StringComparer.OrdinalIgnoreCase) &&
                kind is not null && MunicipalAcquisition.Link(evidenceUrl, link.GetAttribute("href")) is { } uri &&
                IsSameOriginCandidate(uri, evidenceUrl) && !candidates.Any(candidate => candidate.Url == uri && candidate.Kind == kind))
            {
                candidates.Add(new SourceCandidate(uri, evidenceUrl, kind));
                if (candidates.Count == 100)
                {
                    break;
                }
            }
        }

        return candidates;
    }

    private static bool IsSameOriginCandidate(Uri uri, Uri evidenceUrl) =>
        IsHttpsCandidate(uri) && uri.Query.Length == 0 && uri.IdnHost.Equals(evidenceUrl.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        uri.Port == evidenceUrl.Port;

    private static void ValidateEvidence(int length, Uri evidenceUrl)
    {
        if (!IsHttpsCandidate(evidenceUrl) || length > 1_000_000 ||
            evidenceUrl.Fragment.Length != 0 || evidenceUrl.Query.Length != 0 || evidenceUrl.AbsoluteUri.Length > 2048)
        {
            throw new ArgumentException("Discovery requires a bounded document and an HTTPS evidence URL without a query or fragment.");
        }
    }

    private static bool IsHttpsCandidate(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
        (IPAddress.TryParse(uri.IdnHost.Trim('[', ']'), out var address)
            ? SourcePolicy.IsPublicAddress(address)
            : uri.HostNameType == UriHostNameType.Dns && uri.IdnHost.TrimEnd('.').Contains('.'));
}
