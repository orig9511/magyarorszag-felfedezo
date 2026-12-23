using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Momap.DataEngine.Ingestion;

internal sealed record CachedSourceResponse(
    string Key, string? ETag, DateTimeOffset? LastModified, string ContentType, byte[] Content, string ContentHash)
{
    internal const int MaximumContentBytes = 128 * 1024;
}

// The disk variant uses 256 fixed-size slots. Collisions invalidate the older entry rather
// than allowing validators to cross source or URI boundaries. Bodies are always revalidated.
internal sealed class ConditionalResponseCache(string? directory)
{
    private const int MaximumFileBytes = 192 * 1024;
    private readonly Dictionary<string, CachedSourceResponse> entries = new(StringComparer.Ordinal);
    private readonly object sync = new();

    internal static string Key(Guid sourceId, Uri uri) =>
        LocalRawPayloadStore.Sha256(Encoding.UTF8.GetBytes($"{sourceId:D}\n{uri.AbsoluteUri}"));

    internal async Task<CachedSourceResponse?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        if (directory is null)
        {
            lock (sync)
            {
                return entries.GetValueOrDefault(key);
            }
        }

        try
        {
            await using var file = new FileStream(Slot(key), FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, bufferSize: 4096, useAsync: true);
            if (file.Length > MaximumFileBytes)
            {
                return null;
            }

            var response = await JsonSerializer.DeserializeAsync<CachedSourceResponse>(file, cancellationToken: cancellationToken);
            return response is { Content.Length: <= CachedSourceResponse.MaximumContentBytes } &&
                response.Key == key &&
                response.ContentHash == LocalRawPayloadStore.Sha256(response.Content) &&
                !string.IsNullOrWhiteSpace(response.ContentType) &&
                (response.ETag is null || EntityTagHeaderValue.TryParse(response.ETag, out var etag) && etag.Tag != "*") &&
                (response.ETag is not null || response.LastModified is not null)
                    ? response : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    internal async Task WriteAsync(string key, CachedSourceResponse? response, CancellationToken cancellationToken)
    {
        if (directory is null)
        {
            lock (sync)
            {
                entries.Remove(key);
                if (response is not null)
                {
                    if (entries.Count == 32)
                    {
                        entries.Remove(entries.Keys.First());
                    }

                    entries.Add(key, response);
                }
            }

            return;
        }

        var slot = Slot(key);
        var temporary = slot + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (response is null)
            {
                if (await ReadAsync(key, cancellationToken) is not null)
                {
                    File.Delete(slot);
                }

                return;
            }

            Directory.CreateDirectory(directory);
            await using (var file = File.Create(temporary))
            {
                await JsonSerializer.SerializeAsync(file, response, cancellationToken: cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, slot, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Cache availability must not turn a successfully fetched response into a failed fetch.
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A failed cleanup does not change the acquisition outcome.
            }
        }
    }

    private string Slot(string key) => Path.Combine(directory!, key[..2] + ".json");
}
