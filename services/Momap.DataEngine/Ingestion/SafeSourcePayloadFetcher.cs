using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public sealed class SourceFetchException(string code, TimeSpan? retryAfter = null) : Exception(code)
{
    public string Code { get; } = code;
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

public interface IHostAddressResolver
{
    Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken);
}

public sealed class SystemHostAddressResolver : IHostAddressResolver
{
    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
        Dns.GetHostAddressesAsync(host, cancellationToken);
}

public static class SecureHttpHandlerFactory
{
    public static SocketsHttpHandler Create(DataEngineOptions options, IHostAddressResolver resolver) =>
        new()
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ConnectCallback = async (context, cancellationToken) =>
            {
                var host = context.DnsEndPoint.Host.TrimEnd('.');
                if (!options.AllowedHosts.Any(allowed =>
                        allowed.Trim().TrimEnd('.').Equals(host, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new HttpRequestException("Outbound host is not allowlisted.");
                }

                var addresses = await resolver.ResolveAsync(host, cancellationToken);
                if (addresses.Length == 0 || addresses.Any(address => !SourcePolicy.IsPublicAddress(address)))
                {
                    throw new HttpRequestException("Outbound host resolves to a blocked address.");
                }

                Exception? lastError = null;
                foreach (var address in addresses)
                {
                    var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    try
                    {
                        await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch (Exception exception) when (exception is SocketException or OperationCanceledException)
                    {
                        socket.Dispose();
                        lastError = exception;
                        if (exception is OperationCanceledException)
                        {
                            throw;
                        }
                    }
                }

                throw new HttpRequestException("Could not connect to the approved source host.", lastError);
            }
        };
}

public sealed class SafeSourcePayloadFetcher(
    HttpClient httpClient,
    DataEngineOptions options,
    ILogger<SafeSourcePayloadFetcher> logger) : ISourcePayloadFetcher
{
    private const int MaximumCachedResponses = 32;
    private const int MaximumCachedResponseBytes = 128 * 1024;
    private readonly Dictionary<(Guid SourceId, Uri Uri), CachedResponse> cachedResponses = [];
    private readonly object cacheLock = new();

    private sealed record CachedResponse(
        EntityTagHeaderValue? ETag,
        DateTimeOffset? LastModified,
        SourcePayload Payload);

    private static readonly HashSet<string> AllowedMediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/json",
        "application/ld+json",
        "application/rss+xml",
        "application/xml",
        "text/xml",
        "text/calendar",
        "text/html",
        "application/xhtml+xml"
    };

    public Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken) =>
        FetchAsync(source, null, null, null, cancellationToken);

    internal async Task<SourcePayload> FetchAsync(
        DataSource source,
        Uri? page,
        Func<Uri, bool>? isInScope,
        Func<CancellationToken, Task>? beforeSend,
        CancellationToken cancellationToken)
    {
        var decision = new SourcePolicy(options).Evaluate(source);
        if (!decision.Allowed || !string.Equals(source.AccessMethod, "https", StringComparison.OrdinalIgnoreCase))
        {
            throw new SourceFetchException(decision.Allowed ? "fixture_fetcher_not_registered" : decision.Code);
        }

        if (!Uri.TryCreate(source.OriginUrl, UriKind.Absolute, out var currentUri))
        {
            throw new SourceFetchException("invalid_source_url");
        }

        var requestCount = 0;
        for (var attempt = 0; attempt <= options.MaxRetries; attempt++)
        {
            try
            {
                var result = await FetchWithRedirectsAsync(
                    source.Id, page ?? currentUri, isInScope, beforeSend, cancellationToken, () => requestCount++);
                return result with { RequestCount = requestCount };
            }
            catch (SourceFetchException exception) when (
                (exception.Code is "http_429" or "http_server_error") && attempt < options.MaxRetries)
            {
                var delay = exception.RetryAfter ??
                    TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, attempt) + Random.Shared.NextDouble() * 0.5));
                logger.LogWarning(
                    "Source request will be retried. Code: {ErrorCode}; Attempt: {Attempt}",
                    exception.Code,
                    attempt + 1);
                await Task.Delay(delay, cancellationToken);
            }
        }

        throw new SourceFetchException("retry_limit_exceeded");
    }

    private async Task<SourcePayload> FetchWithRedirectsAsync(
        Guid sourceId,
        Uri initialUri,
        Func<Uri, bool>? isInScope,
        Func<CancellationToken, Task>? beforeSend,
        CancellationToken cancellationToken,
        Action countRequest)
    {
        var currentUri = initialUri;
        for (var redirect = 0; redirect <= options.MaximumRedirects; redirect++)
        {
            ValidateRequestUri(currentUri);
            if (isInScope is not null && !isInScope(currentUri))
            {
                throw new SourceFetchException("municipal_url_out_of_scope");
            }

            if (beforeSend is not null)
            {
                await beforeSend(cancellationToken);
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.RequestTimeoutSeconds));
            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            request.Headers.UserAgent.ParseAdd("MomapDataEngine/1.0");
            request.Headers.Accept.ParseAdd("application/json, application/ld+json, application/rss+xml, application/xml, text/calendar, text/html");
            var cacheKey = (sourceId, currentUri);
            CachedResponse? cached;
            lock (cacheLock)
            {
                cachedResponses.TryGetValue(cacheKey, out cached);
            }

            if (cached?.ETag is { } etag)
            {
                request.Headers.IfNoneMatch.Add(etag);
            }

            request.Headers.IfModifiedSince = cached?.LastModified;
            countRequest();

            HttpResponseMessage response;
            try
            {
                response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new SourceFetchException("request_timeout");
            }
            catch (HttpRequestException)
            {
                throw new SourceFetchException("network_request_failed");
            }

            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotModified)
                {
                    if (cached is null)
                    {
                        throw new SourceFetchException("unexpected_not_modified");
                    }

                    if (response.Headers.CacheControl?.NoStore == true || response.Headers.Vary.Count > 0)
                    {
                        RememberResponse(cacheKey, null);
                    }

                    return cached.Payload with { Content = cached.Payload.Content.ToArray() };
                }

                if ((int)response.StatusCode is >= 300 and < 400 &&
                    response.Headers.Location is { } location)
                {
                    if (redirect == options.MaximumRedirects)
                    {
                        throw new SourceFetchException("redirect_limit_exceeded");
                    }

                    RememberResponse(cacheKey, null);
                    currentUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
                    continue;
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    var retryAfter = response.Headers.RetryAfter?.Delta;
                    retryAfter ??= response.Headers.RetryAfter?.Date is { } retryDate
                        ? retryDate - DateTimeOffset.UtcNow
                        : null;
                    if (retryAfter > TimeSpan.FromSeconds(30))
                    {
                        throw new SourceFetchException("retry_after_exceeds_limit");
                    }

                    throw new SourceFetchException(
                        "http_429",
                        retryAfter is { } delay ? (delay < TimeSpan.Zero ? TimeSpan.Zero : delay) : null);
                }

                if ((int)response.StatusCode >= 500)
                {
                    throw new SourceFetchException("http_server_error");
                }

                if (!response.IsSuccessStatusCode)
                {
                    throw new SourceFetchException("http_request_rejected");
                }

                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (mediaType is null || !AllowedMediaTypes.Contains(mediaType))
                {
                    throw new SourceFetchException("unsupported_content_type");
                }

                if (response.Content.Headers.ContentLength > options.MaximumPayloadBytes)
                {
                    throw new SourceFetchException("payload_too_large");
                }

                byte[] body;
                try
                {
                    body = await ReadBoundedAsync(response, options.MaximumPayloadBytes, timeout.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new SourceFetchException("request_timeout");
                }

                var payload = new SourcePayload(body, mediaType, currentUri, 0);
                var responseEtag = response.Headers.ETag is { Tag: not "*" } validatedEtag ? validatedEtag : null;
                var lastModified = response.Content.Headers.LastModified;
                var canCache = body.Length <= MaximumCachedResponseBytes &&
                    response.StatusCode == HttpStatusCode.OK &&
                    response.Headers.CacheControl?.NoStore != true &&
                    response.Headers.Vary.Count == 0 &&
                    (responseEtag is not null || lastModified.HasValue);
                RememberResponse(
                    cacheKey,
                    canCache ? new CachedResponse(responseEtag, lastModified, payload with { Content = body.ToArray() }) : null);
                return payload;
            }
        }

        throw new SourceFetchException("redirect_limit_exceeded");
    }

    private void RememberResponse((Guid SourceId, Uri Uri) key, CachedResponse? response)
    {
        lock (cacheLock)
        {
            cachedResponses.Remove(key);
            if (response is null)
            {
                return;
            }

            if (cachedResponses.Count == MaximumCachedResponses)
            {
                cachedResponses.Remove(cachedResponses.Keys.First());
            }

            cachedResponses.Add(key, response);
        }
    }

    private void ValidateRequestUri(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length > 0 ||
            !options.AllowedHosts.Any(host =>
                host.Trim().TrimEnd('.').Equals(uri.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)))
        {
            throw new SourceFetchException("redirect_host_not_allowlisted");
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(
        HttpResponseMessage response,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream(Math.Min(maximumBytes, 16_384));
        var chunk = new byte[8192];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > maximumBytes)
            {
                throw new SourceFetchException("payload_too_large");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}

public sealed class LocalRawPayloadStore(DataEngineOptions options) : IRawPayloadStore
{
    public async Task<string> PutAsync(
        string sha256,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        if (sha256.Length != 64 || sha256.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("A SHA-256 object key is required.", nameof(sha256));
        }

        var directory = Path.GetFullPath(options.RawPayloadDirectory);
        Directory.CreateDirectory(directory);
        var objectKey = Path.Combine("sha256", sha256[..2], sha256);
        var destination = Path.Combine(directory, objectKey);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        if (File.Exists(destination))
        {
            return objectKey.Replace(Path.DirectorySeparatorChar, '/');
        }

        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $"{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(temporary, content.ToArray(), cancellationToken);
            try
            {
                File.Move(temporary, destination, overwrite: false);
            }
            catch (IOException) when (File.Exists(destination))
            {
                File.Delete(temporary);
            }
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }

        return objectKey.Replace(Path.DirectorySeparatorChar, '/');
    }

    public static string Sha256(ReadOnlySpan<byte> content) =>
        Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
}
