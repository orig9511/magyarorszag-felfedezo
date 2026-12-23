using Microsoft.AspNetCore.Http;

namespace Momap.Api.Configuration;

public static class DeploymentConfiguration
{
    public static SameSiteMode ParseSameSite(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "none" => SameSiteMode.None,
            "lax" => SameSiteMode.Lax,
            _ => SameSiteMode.Strict
        };
}
