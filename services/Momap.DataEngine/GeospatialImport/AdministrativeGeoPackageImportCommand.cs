using Momap.Infrastructure.GeospatialImport;

namespace Momap.DataEngine.GeospatialImport;

internal static class AdministrativeGeoPackageImportCommand
{
    private const string OfficialSha256 =
        "ebac9e448f61a127ee99d8b6537c470756f15694cf938f39778f88ce5324348a";
    private const string ConfigurationSection = "Momap:AdministrativeGeoPackage";

    public static AdministrativeGeoPackageImportRequest Parse(
        IEnumerable<string> arguments,
        IConfiguration configuration)
    {
        string? inputPath = null;
        string? sha256 = null;
        var download = false;
        using var iterator = arguments.GetEnumerator();
        while (iterator.MoveNext())
        {
            switch (iterator.Current)
            {
                case "--input":
                    inputPath = ReadValue(iterator, "--input");
                    break;
                case "--sha256":
                    sha256 = ReadValue(iterator, "--sha256");
                    break;
                case "--download":
                    download = true;
                    break;
                default:
                    throw new ArgumentException(
                        $"Unknown import-admin-boundaries argument '{iterator.Current}'.");
            }
        }

        var section = configuration.GetSection(ConfigurationSection);
        inputPath ??= section["InputPath"];
        sha256 ??= section["ExpectedSha256"];
        if (string.IsNullOrWhiteSpace(sha256) && download)
        {
            sha256 = OfficialSha256;
        }

        if (string.IsNullOrWhiteSpace(sha256))
        {
            throw new ArgumentException(
                "Provide --sha256 (or Momap:AdministrativeGeoPackage:ExpectedSha256) for checksum verification.");
        }

        if (!download && string.IsNullOrWhiteSpace(inputPath))
        {
            throw new ArgumentException(
                "Provide --input <path>, configure Momap:AdministrativeGeoPackage:InputPath, or use --download.");
        }

        return new AdministrativeGeoPackageImportRequest
        {
            InputPath = inputPath,
            ExpectedSha256 = sha256,
            DownloadOfficialSource = download,
            NamespaceField = section["NamespaceField"] ?? "namespace",
            NamespaceValue = section["NamespaceValue"] ?? "HU.AU.CY",
            AdminCodeField = section["AdminCodeField"] ?? "shn",
            NameField = section["NameField"] ?? "namn",
            LayerName = section["LayerName"],
            ExpectedFeatureCount = int.TryParse(section["ExpectedFeatureCount"], out var count) ? count : 20
        };
    }

    private static string ReadValue(IEnumerator<string> iterator, string argumentName)
    {
        if (!iterator.MoveNext() || string.IsNullOrWhiteSpace(iterator.Current))
        {
            throw new ArgumentException($"Expected a value after {argumentName}.");
        }

        return iterator.Current;
    }
}
