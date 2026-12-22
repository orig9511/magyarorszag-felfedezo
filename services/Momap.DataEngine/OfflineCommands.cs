using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Intelligence;

namespace Momap.DataEngine;

internal static class OfflineCommands
{
    private static readonly JsonSerializerOptions DiscoveryOutput = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    internal static bool Matches(string? command) =>
        command is "discover-sitemap" or "batch-export" or "batch-import";

    internal static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        try
        {
            switch (args)
            {
                case ["discover-sitemap", var inputPath, var evidenceUrl]:
                    var document = await ReadSmallFileAsync(inputPath, cancellationToken);
                    var candidates = SourceDiscovery.FromSitemap(document, new Uri(evidenceUrl, UriKind.Absolute));
                    Console.WriteLine(JsonSerializer.Serialize(candidates, DiscoveryOutput));
                    return 0;
                case ["batch-export", var workspace, var jobId, var source, var expires, var approvedEvidence]:
                    var exportGateway = new SubscriptionBatchGateway(workspace, TimeProvider.System);
                    var evidence = await ReadSmallFileAsync(approvedEvidence, cancellationToken);
                    var task = await exportGateway.ExportAsync(Guid.Parse(jobId), new Uri(source, UriKind.Absolute),
                        new System.Text.UTF8Encoding(false, true).GetString(evidence),
                        DateTimeOffset.ParseExact(expires, "O", CultureInfo.InvariantCulture), cancellationToken);
                    Console.WriteLine($"Exported batch task {task.JobId:D}.");
                    return 0;
                case ["batch-import", var workspace, var resultPath]:
                    var importGateway = new SubscriptionBatchGateway(workspace, TimeProvider.System);
                    var accepted = await importGateway.ImportAsync(resultPath, cancellationToken);
                    Console.WriteLine($"Accepted {accepted} new proposals for review.");
                    return 0;
                default:
                    Console.Error.WriteLine("Invalid offline command arguments. See docs/di/agent-a/offline-tools.md.");
                    return 2;
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or FormatException or JsonException or System.Xml.XmlException or SourceFetchException)
        {
            Console.Error.WriteLine($"Offline command failed ({exception.GetType().Name}).");
            return 1;
        }
    }

    private static async Task<byte[]> ReadSmallFileAsync(string path, CancellationToken cancellationToken)
    {
        using var file = File.OpenRead(path);
        const int limit = 1_000_000;
        if (file.Length > limit)
        {
            throw new InvalidDataException("Input exceeds the offline byte limit.");
        }

        var buffer = new byte[limit + 1];
        var count = await file.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        return count <= limit ? buffer[..count] : throw new InvalidDataException("Input exceeds the offline byte limit.");
    }
}
