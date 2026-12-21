using System.Net;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public sealed record SourcePolicyDecision(bool Allowed, string Code)
{
    public static SourcePolicyDecision Permit { get; } = new(true, "allowed");
    public static SourcePolicyDecision Deny(string code) => new(false, code);
}

public sealed class SourcePolicy(DataEngineOptions options)
{
    private static readonly HashSet<string> SupportedAdapters = new(StringComparer.OrdinalIgnoreCase)
    {
        "api",
        "rss",
        "ics",
        "jsonld",
        "html"
    };

    public SourcePolicyDecision Evaluate(DataSource source)
    {
        if (!options.Enabled)
        {
            return SourcePolicyDecision.Deny("engine_disabled");
        }

        if (!source.Enabled || !string.Equals(source.ApprovalStatus, "approved", StringComparison.OrdinalIgnoreCase))
        {
            return SourcePolicyDecision.Deny("source_not_approved_or_disabled");
        }

        if (source.ReviewedAt is null ||
            string.IsNullOrWhiteSpace(source.LegalBasis) ||
            string.IsNullOrWhiteSpace(source.LicenseUrl) ||
            string.IsNullOrWhiteSpace(source.Attribution) ||
            string.IsNullOrWhiteSpace(source.RobotsPolicy) ||
            string.IsNullOrWhiteSpace(source.Owner))
        {
            return SourcePolicyDecision.Deny("source_policy_incomplete");
        }

        if (!string.Equals(source.AccessMethod, "fixture", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(source.RobotsPolicy, "allowed", StringComparison.OrdinalIgnoreCase))
        {
            return SourcePolicyDecision.Deny("robots_policy_not_approved");
        }

        if (source.RequestBudget <= 0 || source.MonthlyCostCap < 0)
        {
            return SourcePolicyDecision.Deny("source_budget_unconfigured");
        }

        if (!SupportedAdapters.Contains(source.AdapterType))
        {
            return SourcePolicyDecision.Deny("adapter_disabled_or_unsupported");
        }

        if (string.Equals(source.AccessMethod, "fixture", StringComparison.OrdinalIgnoreCase))
        {
            return options.FixtureModeEnabled
                ? SourcePolicyDecision.Permit
                : SourcePolicyDecision.Deny("fixture_mode_disabled");
        }

        if (!options.NetworkFetchEnabled)
        {
            return SourcePolicyDecision.Deny("network_fetch_disabled");
        }

        if (!string.Equals(source.AccessMethod, "https", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(source.OriginUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            uri.UserInfo.Length > 0)
        {
            return SourcePolicyDecision.Deny("https_source_required");
        }

        return options.AllowedHosts.Any(host =>
                string.Equals(host.Trim().TrimEnd('.'), uri.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase))
            ? SourcePolicyDecision.Permit
            : SourcePolicyDecision.Deny("host_not_allowlisted");
    }

    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            return false;
        }

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] != 0 &&
                bytes[0] != 10 &&
                bytes[0] != 127 &&
                !(bytes[0] == 100 && bytes[1] is >= 64 and <= 127) &&
                !(bytes[0] == 169 && bytes[1] == 254) &&
                !(bytes[0] == 172 && bytes[1] is >= 16 and <= 31) &&
                !(bytes[0] == 192 && bytes[1] == 168) &&
                !(bytes[0] == 192 && bytes[1] == 0) &&
                !(bytes[0] == 192 && bytes[1] == 88 && bytes[2] == 99) &&
                !(bytes[0] == 198 && bytes[1] is 18 or 19) &&
                !(bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100) &&
                !(bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113) &&
                bytes[0] < 224;
        }

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();
            return !address.IsIPv6LinkLocal &&
                !address.IsIPv6SiteLocal &&
                !address.IsIPv6Multicast &&
                (bytes[0] & 0xFE) != 0xFC &&
                !(bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8);
        }

        return false;
    }
}
