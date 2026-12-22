using System.Net;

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
        if (!IsHttpsCandidate(evidenceUrl) || document.Length > 1_000_000)
        {
            throw new ArgumentException("Discovery requires a public HTTPS evidence URL and a bounded sitemap.");
        }

        return SitemapLinks.Read(document, evidenceUrl, 100)
            .Where(link => IsHttpsCandidate(link.Uri) &&
                link.Uri.IdnHost.Equals(evidenceUrl.IdnHost, StringComparison.OrdinalIgnoreCase) &&
                link.Uri.Port == evidenceUrl.Port)
            .Select(link => new SourceCandidate(link.Uri, evidenceUrl, link.IsSitemap ? "sitemap" : "page"))
            .ToArray();
    }

    private static bool IsHttpsCandidate(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
        (IPAddress.TryParse(uri.IdnHost.Trim('[', ']'), out var address)
            ? SourcePolicy.IsPublicAddress(address)
            : uri.HostNameType == UriHostNameType.Dns && uri.IdnHost.TrimEnd('.').Contains('.'));
}
