using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Publication;
using Momap.Infrastructure;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Strtree;

namespace Momap.DataEngine.Catalog;

internal static class PoiBatchCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> Categories = ["attraction", "nature", "restaurant", "accommodation", "other"];

    public static async Task<int> RunAsync(string[] args, CancellationToken token)
    {
        try
        {
            if (args.Length != 3 || args[0] is not ("register" or "dry-run" or "stage" or "publish" or "rollback"))
            {
                throw new ArgumentException("Usage: poi-batch register <source.json> <sha256> | dry-run|stage|publish <batch.json> <sha256> | rollback <snapshot-id> --apply");
            }

            var builder = Host.CreateApplicationBuilder([]);
            builder.Logging.ClearProviders();
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
            if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Momap")))
            {
                throw new InvalidOperationException("ConnectionStrings:Momap is required.");
            }

            builder.Services.AddInfrastructure(builder.Configuration);
            using var host = builder.Build();
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MomapDbContext>();
            var publisher = new SnapshotPublisher(db, new LocalSnapshotManifestStorage(
                builder.Configuration["Momap:DataEngine:SnapshotDirectory"] ?? "./data/snapshots"));

            object result;
            if (args[0] == "rollback")
            {
                if (args[2] != "--apply" || !Guid.TryParseExact(args[1], "D", out var snapshotId))
                {
                    throw new ArgumentException("Rollback requires a valid snapshot id and --apply.");
                }

                result = new { Version = await publisher.RollbackAsync(snapshotId, token) };
            }
            else
            {
                var bytes = await ReadBatchAsync(args[1], args[2], token);
                result = args[0] == "register"
                    ? await RegisterAsync(db, publisher, Deserialize<SourceManifest>(bytes), token)
                    : await ImportAsync(db, publisher, Deserialize<Batch>(bytes), Hash(bytes), args[0], token);
            }

            Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
            return 0;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or JsonException or InvalidOperationException or DbUpdateException or Npgsql.NpgsqlException)
        {
            // Database errors can carry values or connection metadata. Report the error type only.
            Console.Error.WriteLine(exception is DbUpdateException or Npgsql.NpgsqlException
                ? $"poi-batch failed: {exception.GetType().Name}"
                : $"poi-batch failed: {exception.Message}");
            return 2;
        }
    }

    private static async Task<byte[]> ReadBatchAsync(string path, string expected, CancellationToken token)
    {
        const int maxBytes = 8 * 1024 * 1024;
        await using var file = File.OpenRead(path);
        if (file.Length is <= 0 or > maxBytes)
        {
            throw new InvalidDataException("Input must be nonempty and at most 8 MiB.");
        }

        var bytes = new byte[(int)file.Length];
        await file.ReadExactlyAsync(bytes, token);
        if (file.ReadByte() != -1 || !string.Equals(Hash(bytes), expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Input SHA-256 does not match the reviewed file.");
        }
        return bytes;
    }

    private static T Deserialize<T>(byte[] bytes) where T : class =>
        JsonSerializer.Deserialize<T>(bytes, JsonOptions) ?? throw new InvalidDataException("Input object is missing.");

    private static async Task<object> RegisterAsync(MomapDbContext db, SnapshotPublisher publisher, SourceManifest manifest, CancellationToken token)
    {
        if (manifest.Id == Guid.Empty || !Text(manifest.Name, 200) || !Https(manifest.OriginUrl) || !Https(manifest.LicenseUrl) ||
            !Text(manifest.LicenseRef, 200) || !Text(manifest.Attribution, 500) || !Text(manifest.Owner, 200))
        {
            throw new InvalidDataException("Incomplete reviewed source registration.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await publisher.AcquirePublicationLockAsync(token);
        var existing = await db.DataSources.FindAsync([manifest.Id], token);
        if (existing is not null)
        {
            if (existing.ApprovalStatus != "approved" || existing.Enabled || existing.AdapterType != "poi-batch" ||
                existing.OriginUrl != manifest.OriginUrl || existing.LicenseUrl != manifest.LicenseUrl ||
                existing.Attribution != manifest.Attribution || existing.Name != manifest.Name ||
                existing.LegalBasis != manifest.LicenseRef || existing.Owner != manifest.Owner)
            {
                throw new InvalidOperationException("Source already exists with different registration or approval.");
            }
            return new { SourceId = manifest.Id, State = "unchanged" };
        }

        db.DataSources.Add(new DataSource
        {
            Id = manifest.Id,
            Name = manifest.Name,
            OriginUrl = manifest.OriginUrl,
            AdapterType = "poi-batch",
            AccessMethod = "offline",
            ApprovalStatus = "approved",
            LegalBasis = manifest.LicenseRef,
            LicenseUrl = manifest.LicenseUrl,
            Attribution = manifest.Attribution,
            Owner = manifest.Owner,
            ReviewedAt = DateTimeOffset.UtcNow,
            Enabled = false,
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new { SourceId = manifest.Id, State = "approved-offline" };
    }

    private static async Task<object> ImportAsync(MomapDbContext db, SnapshotPublisher publisher,
        Batch batch, string checksum, string mode, CancellationToken token)
    {
        if (batch.SourceId == Guid.Empty || !Text(batch.SourceVersion, 200) ||
            batch.SourceSha256 is not { Length: 64 } || !batch.SourceSha256.All(Uri.IsHexDigit) ||
            batch.Rows is not { Length: > 0 and <= 2000 } || batch.Settlements is { Length: > 250 })
        {
            throw new InvalidDataException("Invalid batch metadata or record budget.");
        }

        var dryRun = mode == "dry-run";
        var publish = mode == "publish";
        await using var transaction = await db.Database.BeginTransactionAsync(
            dryRun ? IsolationLevel.RepeatableRead : IsolationLevel.ReadCommitted, token);
        if (!dryRun)
        {
            await publisher.AcquirePublicationLockAsync(token);
        }

        var source = await db.DataSources.AsNoTracking().SingleOrDefaultAsync(item => item.Id == batch.SourceId &&
            item.ApprovalStatus == "approved" && !item.Enabled && item.AdapterType == "poi-batch", token);
        if (source is null || !Text(source.LegalBasis, 200) || !Text(source.Attribution, 500) || !Https(source.LicenseUrl))
        {
            throw new InvalidOperationException("An approved offline source with license and attribution is required.");
        }

        var counties = new STRtree<County>();
        foreach (var county in await db.Counties.AsNoTracking().ToListAsync(token))
        {
            counties.Insert(county.Geometry.EnvelopeInternal, county);
        }

        var cities = await ReadCitiesAsync(db, counties, source.Id, batch.Settlements ?? [], token);
        var requestedNames = batch.Rows.Where(row => row is not null && Text(row.Name, 200))
            .Select(row => Fold(row.Name)).Distinct().ToArray();
        var catalog = (await db.Pois.AsNoTracking().Where(poi => requestedNames.Contains(poi.NormalizedName))
            .ToListAsync(token)).ToLookup(poi => poi.NormalizedName);
        var externalIds = batch.Rows.Where(row => row is not null && Text(row.ExternalId, 240))
            .Select(row => row.ExternalId).Distinct(StringComparer.Ordinal).ToArray();
        var existing = await (
            from provenance in db.PoiSources
            join poi in db.Pois on provenance.PoiId equals poi.Id
            where provenance.SourceId == source.Id && provenance.ExternalId != null && externalIds.Contains(provenance.ExternalId)
            select new { provenance.ExternalId, provenance.ContentHash, Poi = poi }
        ).AsTracking().ToDictionaryAsync(row => row.ExternalId!, StringComparer.Ordinal, token);

        var now = DateTimeOffset.UtcNow;
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var accepted = new List<Poi>();
        var skipped = new List<object>();
        var changed = new List<(Poi Poi, Settlement? City)>();
        var added = 0;
        var unchanged = 0;
        foreach (var row in batch.Rows)
        {
            string? reason = null;
            if (row is null || !Text(row.ExternalId, 240) || !Text(row.Name, 200) ||
                row.Category is null || !Categories.Contains(row.Category) || !Https(row.Url) ||
                (row.City is not null && !Text(row.City, 200)) ||
                !TryPoint(row.Longitude, row.Latitude, out _))
            {
                reason = "invalid-required-fields";
            }
            else if (!seenIds.Add(row.ExternalId))
            {
                reason = "duplicate-external-id";
            }

            if (reason is not null || row is null)
            {
                skipped.Add(new { ExternalId = row?.ExternalId, Reason = reason });
                continue;
            }

            TryPoint(row.Longitude, row.Latitude, out var point);
            var county = CountyFor(counties, point);
            Settlement? city = null;
            if (county is null || (row.City is not null &&
                (!cities.TryGetValue(Fold(row.City), out city) || city.CountyId != county.Id)))
            {
                skipped.Add(new { row.ExternalId, Reason = "outside-known-county-or-settlement" });
                continue;
            }

            var name = string.Join(' ', row.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            var normalized = Fold(name);
            var fingerprint = Hash(JsonSerializer.SerializeToUtf8Bytes(
                new { name, row.Category, Point = new[] { point.X, point.Y }, row.Url, row.City }, JsonOptions));
            if (existing.TryGetValue(row.ExternalId, out var match))
            {
                if (match.ContentHash != fingerprint)
                {
                    skipped.Add(new { row.ExternalId, Reason = "changed-existing-row-requires-review" });
                    continue;
                }

                if (publish && match.Poi.LifecycleStatus == "draft")
                {
                    changed.Add((match.Poi, city));
                }
                else
                {
                    unchanged++;
                }
                accepted.Add(match.Poi);
                continue;
            }

            if (catalog[normalized].Concat(accepted.Where(poi => poi.NormalizedName == normalized)).Any(poi =>
                    poi.CountyId == county.Id && poi.Category == row.Category && poi.Location.IsWithinDistance(point, 0.0007)))
            {
                skipped.Add(new { row.ExternalId, Reason = "same-name-nearby" });
                continue;
            }

            if (publish)
            {
                skipped.Add(new { row.ExternalId, Reason = "stage-and-review-first" });
                continue;
            }

            var poi = new Poi
            {
                Id = Guid.NewGuid(),
                CountyId = county.Id,
                Name = name,
                NormalizedName = normalized,
                Category = row.Category!,
                Location = point,
                SourceQuality = 0.8m,
                CreatedAt = now,
                UpdatedAt = now,
            };
            accepted.Add(poi);
            added++;
            if (!dryRun)
            {
                db.Pois.Add(poi);
                db.PoiSources.Add(new PoiSource
                {
                    Id = Guid.NewGuid(),
                    PoiId = poi.Id,
                    SourceId = source.Id,
                    ExternalId = row.ExternalId,
                    Url = row.Url,
                    FirstSeen = now,
                    LastSeen = now,
                    ContentHash = fingerprint,
                    LicenseRef = source.LegalBasis!,
                });
            }
        }

        string? publishedVersion = null;
        Guid? previousSnapshot = null;
        if (publish && changed.Count > 0)
        {
            previousSnapshot = await db.SnapshotVersions.Where(item => item.State == "published")
                .Select(item => (Guid?)item.Id).SingleOrDefaultAsync(token);
            if (previousSnapshot is null)
            {
                var baseline = await publisher.PublishInTransactionAsync(now, token);
                previousSnapshot = await db.SnapshotVersions.Where(item => item.Version == baseline.Version)
                    .Select(item => item.Id).SingleAsync(token);
            }

            foreach (var (poi, city) in changed)
            {
                if (city is not null && db.Entry(city).State == EntityState.Detached)
                {
                    // New anchor rows are visible only after the reviewed publication transaction.
                    db.Settlements.Add(city);
                }
                poi.SettlementId = city?.Id;
                poi.LifecycleStatus = "published";
                poi.PublishedAt = now;
                poi.UpdatedAt = now;
                poi.Version++;
            }
        }

        if (!dryRun && (added > 0 || changed.Count > 0))
        {
            db.ScrapeRuns.Add(new ScrapeRun
            {
                Id = Guid.NewGuid(),
                SourceId = source.Id,
                StartedAt = now,
                CompletedAt = now,
                Status = "completed",
                CorrelationId = $"poi-batch:{mode}:{batch.SourceVersion}:{batch.SourceSha256}",
                Fetched = batch.Rows.Length,
                Parsed = batch.Rows.Length,
                Accepted = added + changed.Count,
                Quarantined = skipped.Count,
                Deduped = unchanged,
            });
            await db.SaveChangesAsync(token);
            if (changed.Count > 0)
            {
                publishedVersion = (await publisher.PublishInTransactionAsync(now, token)).Version;
            }
            await transaction.CommitAsync(token);
        }

        return new
        {
            Mode = mode,
            SourceId = source.Id,
            batch.SourceVersion,
            BatchSha256 = checksum,
            Input = batch.Rows.Length,
            Added = added,
            Unchanged = unchanged,
            Published = changed.Count,
            Snapshot = publishedVersion,
            PreviousSnapshot = previousSnapshot,
            Skipped = skipped
        };
    }

    private static async Task<Dictionary<string, Settlement>> ReadCitiesAsync(MomapDbContext db,
        STRtree<County> counties, Guid sourceId, CityAnchor[] rows, CancellationToken token)
    {
        var result = new Dictionary<string, Settlement>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row is null || !Text(row.City, 200) || !Text(row.ExternalId, 240) ||
                !TryPoint(row.Longitude, row.Latitude, out var point) || CountyFor(counties, point) is not { } county)
            {
                throw new InvalidDataException("Invalid settlement anchor or missing county coverage.");
            }

            var name = Fold(row.City);
            var existing = await db.Settlements.SingleOrDefaultAsync(
                city => city.CountyId == county.Id && (city.NormalizedName == name || city.Name == row.City), token);
            if (!result.TryAdd(name, existing ?? new Settlement
            {
                Id = Guid.NewGuid(),
                CountyId = county.Id,
                Name = row.City,
                NormalizedName = name,
                Code = $"poi-batch:{sourceId:N}:{row.ExternalId}",
                Centroid = point,
            }))
            {
                throw new InvalidDataException("Duplicate settlement anchor.");
            }
        }
        return result;
    }

    private static County? CountyFor(STRtree<County> counties, Point point)
    {
        var matches = counties.Query(point.EnvelopeInternal).Where(county => county.Geometry.Covers(point)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static bool TryPoint(double? lng, double? lat, out Point point)
    {
        if (lng is >= -180 and <= 180 && lat is >= -90 and <= 90)
        {
            point = new Point(lng.Value, lat.Value) { SRID = 4326 };
            return true;
        }
        point = null!;
        return false;
    }

    private static bool Text(string? value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);

    private static bool Https(string? value) =>
        Text(value, 2048) && Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo);

    private static string Fold(string value) => string.Concat(value.Normalize(NormalizationForm.FormD)
        .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        .Trim().ToLowerInvariant();

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private sealed record SourceManifest(Guid Id, string Name, string OriginUrl, string LicenseUrl, string LicenseRef, string Attribution, string Owner);
    private sealed record Batch(Guid SourceId, string SourceVersion, string SourceSha256, CityAnchor[]? Settlements, Row[] Rows);
    private sealed record CityAnchor(string City, string ExternalId, double? Longitude, double? Latitude);
    private sealed record Row(string ExternalId, string Name, string Category, string? City, double? Longitude, double? Latitude, string Url);
}
