namespace Momap.Api.Configuration;

public sealed class MomapOptions
{
    public const string SectionName = "Momap";

    public string[] AllowedOrigins { get; set; } = ["http://localhost:4200"];

    public static bool IsValidOrigin(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
        uri.UserInfo.Length == 0 &&
        uri.Query.Length == 0 &&
        uri.Fragment.Length == 0 &&
        uri.AbsolutePath == "/";
}
