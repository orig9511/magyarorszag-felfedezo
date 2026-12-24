using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Publication;
using Momap.Infrastructure;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite.Geometries;

namespace Momap.DataEngine.Catalog;

// Offline intake only. A candidate is not an approved source, a moderation decision,
// or a published event. No network adapter is used by this command.
public static class EditorialEventBatch
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    private static readonly TimeZoneInfo Budapest = TimeZoneInfo.FindSystemTimeZoneById("Europe/Budapest");

    public sealed record Coordinates(double Longitude, double Latitude, string SourceUrl, string Accuracy);
    public sealed record Candidate(string ExternalId, string Title, string City, string Venue, string Address,
        string StartTime, string Timezone, string? EndTime, string Genre, string Category, string SourceUrl,
        Coordinates Coordinates, string CheckedOn, string RightsStatus, string PublicationStatus, bool Sponsored);
    public sealed record Manifest(string Schema, string Date, string Purpose, Dictionary<string, int> Counts, Candidate[] Events);
    public sealed record Approval(string ExternalId, Guid SourceId, string LicenseUrl, string RightsEvidence,
        DateTimeOffset RecheckedAt, bool VenueConfirmed, bool EventConfirmed);
    public sealed record Review(string CandidateSha256, Approval[] Approvals);
    public sealed record ReviewedSource(Guid Id, string Name, string OriginUrl, string LegalBasis,
        string LicenseUrl, string Attribution, string Owner, string RightsEvidence, string RobotsPolicy);
    public sealed record StageResult(int Inserted, int Unchanged, Guid[] StagingIds);

    public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static Manifest ReadManifest(byte[] bytes)
    {
        var manifest = Read<Manifest>(bytes);
        if (manifest.Schema != "momap-editorial-event-candidates-v1" ||
            !DateOnly.TryParseExact(manifest.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            manifest.Events is not { Length: > 0 and <= 200 } || manifest.Counts is null)
        {
            throw new InvalidDataException("Invalid candidate manifest.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var fingerprints = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in manifest.Events)
        {
            if (row is null || !Text(row.ExternalId, 240) || !ids.Add(row.ExternalId) ||
                !Text(row.Title, 300) || !Text(row.Venue, 200) || !Text(row.Address, 500) ||
                !Text(row.Genre, 80) || row.Category != "event" || row.Timezone != "Europe/Budapest" ||
                row.RightsStatus != "review_required" || row.PublicationStatus != "candidate" || row.Sponsored ||
                row.CheckedOn != manifest.Date || !Https(row.SourceUrl) || row.Coordinates is null ||
                !Https(row.Coordinates.SourceUrl) || !Text(row.Coordinates.Accuracy, 200) ||
                !InPilotCity(row.City, row.Coordinates) || !LocalTime(row.StartTime, out var start) ||
                DateOnly.FromDateTime(start.DateTime) < date ||
                (row.EndTime is not null && (!LocalTime(row.EndTime, out var end) || end < start)))
            {
                throw new InvalidDataException("Candidate has invalid, duplicate, non-organic or incomplete data.");
            }

            var normalized = Normalize(row);
            if (normalized.ReasonCodes.Count != 0 || !fingerprints.Add(normalized.Fingerprint))
            {
                throw new InvalidDataException("Candidate normalization failed or fingerprint was duplicated.");
            }
        }

        if (manifest.Counts.Count != manifest.Events.Select(row => row.City).Distinct().Count() ||
            manifest.Events.GroupBy(row => row.City).Any(group =>
                !manifest.Counts.TryGetValue(group.Key, out var expected) || expected != group.Count()))
        {
            throw new InvalidDataException("Declared city counts do not match the candidate list.");
        }

        return manifest;
    }

    public static IReadOnlyList<(Candidate Candidate, Approval Approval)> SelectApproved(
        Manifest manifest, string checksum, Review review, DateTimeOffset now)
    {
        if (!string.Equals(checksum, review.CandidateSha256, StringComparison.OrdinalIgnoreCase) ||
            review.Approvals is not { Length: > 0 and <= 200 })
        {
            throw new InvalidDataException("Approval must identify the exact candidate file and contain selected records.");
        }

        var byId = manifest.Events.ToDictionary(row => row.ExternalId, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var selected = new List<(Candidate, Approval)>();
        foreach (var approval in review.Approvals)
        {
            if (approval is null || !Text(approval.ExternalId, 240) || !seen.Add(approval.ExternalId) ||
                !byId.TryGetValue(approval.ExternalId, out var row) || approval.SourceId == Guid.Empty ||
                !Https(approval.LicenseUrl) || !Text(approval.RightsEvidence, 500) ||
                !approval.VenueConfirmed || !approval.EventConfirmed ||
                approval.RecheckedAt < now.AddHours(-48) || approval.RecheckedAt > now ||
                !LocalTime(row.StartTime, out var start) || start <= now)
            {
                throw new InvalidDataException("Approval is incomplete, stale, duplicated, or the event has started.");
            }
            selected.Add((row, approval));
        }
        return selected;
    }

    public static bool IsApprovedOfflineSource(DataSource source, Candidate row, Approval approval) =>
        source.Id == approval.SourceId && source.ApprovalStatus == "approved" &&
        source.AdapterType == "event-batch" && source.AccessMethod == "offline" &&
        !source.Enabled && source.RequestBudget == 0 && source.MonthlyCostCap == 0 &&
        source.ReviewedAt is not null && source.RobotsPolicy == "allowed" &&
        Text(source.LegalBasis, 512) && Text(source.Attribution, 512) && Text(source.Owner, 256) &&
        Https(source.OriginUrl) && Https(source.LicenseUrl) &&
        source.LicenseUrl == approval.LicenseUrl && Https(row.SourceUrl) &&
        new Uri(source.OriginUrl).IdnHost == new Uri(row.SourceUrl).IdnHost;

    public static async Task<StageResult> StageAsync(MomapDbContext db, IRawPayloadStore storage,
        SnapshotPublisher publisher, byte[] bytes, Review review, DateTimeOffset now, CancellationToken token)
    {
        var manifest = ReadManifest(bytes);
        var checksum = Hash(bytes);
        var selected = SelectApproved(manifest, checksum, review, now);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await publisher.AcquirePublicationLockAsync(token);

        var inserted = 0;
        var unchanged = 0;
        var ids = new List<Guid>();

        foreach (var (row, approval) in selected)
        {
            var source = await db.DataSources.AsNoTracking().SingleOrDefaultAsync(item => item.Id == approval.SourceId, token);
            if (source is null || !IsApprovedOfflineSource(source, row, approval))
            {
                throw new InvalidOperationException("Selected source has no matching approved offline policy.");
            }

            var normalized = Normalize(row);
            var point = new Point(row.Coordinates.Longitude, row.Coordinates.Latitude) { SRID = 4326 };
            if (!await db.Counties.AsNoTracking().AnyAsync(county => county.Geometry.Contains(point), token))
            {
                throw new InvalidOperationException("Event does not fall within a known administrative boundary.");
            }

            // Stable key per source and editorial identity. Changed records require a separate
            // correction workflow, not an implicit upsert of a reviewed record.
            var key = Hash(Encoding.UTF8.GetBytes("editorial:" + row.ExternalId));
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { Candidate = row, Approval = approval, CandidateSha256 = checksum }, JsonOptions);
            var contentHash = Hash(payload);
            var previous = await db.ScrapeRuns.AsNoTracking()
                .SingleOrDefaultAsync(run => run.SourceId == source.Id && run.IdempotencyKey == key, token);
            if (previous is not null)
            {
                var old = await db.RawImports.AsNoTracking().SingleAsync(record => record.RunId == previous.Id, token);
                if (old.Sha256 != contentHash || previous.Status != "completed")
                {
                    throw new InvalidOperationException("Existing editorial identity differs; use manual correction review.");
                }
                unchanged++;
                ids.Add(await db.StagingRecords.AsNoTracking().Where(record => record.RunId == previous.Id)
                    .Select(record => record.Id).SingleAsync(token));
                continue;
            }

            if (await db.EventSources.AsNoTracking().AnyAsync(item => item.SourceId == source.Id && item.ExternalId == row.ExternalId, token) ||
                await db.StagingRecords.AsNoTracking().AnyAsync(item => item.Fingerprint == normalized.Fingerprint, token))
            {
                throw new InvalidOperationException("Existing source identity or fingerprint requires duplicate review.");
            }

            var run = new ScrapeRun
            {
                Id = Guid.NewGuid(),
                SourceId = source.Id,
                StartedAt = now,
                CompletedAt = now,
                Status = "completed",
                CorrelationId = Guid.NewGuid().ToString("N"),
                IdempotencyKey = key,
                Fetched = 0,
                Parsed = 1,
                Accepted = 1,
                CostEstimate = 0
            };
            var objectKey = await storage.PutAsync(contentHash, payload, token);
            db.ScrapeRuns.Add(run);
            db.RawImports.Add(new RawImport
            {
                Id = Guid.NewGuid(),
                RunId = run.Id,
                SourceId = source.Id,
                ExternalKey = row.ExternalId,
                Sha256 = contentHash,
                ObjectKey = objectKey,
                FetchedAt = now,
                ParseStatus = "stored"
            });
            var staging = EventNormalizer.ToStagingRecord(run.Id, normalized);
            db.StagingRecords.Add(staging);
            ids.Add(staging.Id);
            inserted++;
            await db.SaveChangesAsync(token);
        }

        await tx.CommitAsync(token);
        return new StageResult(inserted, unchanged, ids.ToArray());
    }

    private static async Task<object> RegisterAsync(MomapDbContext db, SnapshotPublisher publisher,
        ReviewedSource row, CancellationToken token)
    {
        if (row.Id == Guid.Empty || !Text(row.Name, 200) || !Https(row.OriginUrl) ||
            !Text(row.LegalBasis, 512) || !Https(row.LicenseUrl) || !Text(row.Attribution, 512) ||
            !Text(row.Owner, 256) || !Text(row.RightsEvidence, 500) || row.RobotsPolicy != "allowed")
        {
            throw new InvalidDataException("Incomplete reviewed source. A documented commercial reuse basis is required.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(token);
        await publisher.AcquirePublicationLockAsync(token);
        if (await db.DataSources.AnyAsync(source => source.Id == row.Id, token))
        {
            throw new InvalidOperationException("Source already exists; review the registered policy instead of overwriting it.");
        }

        db.DataSources.Add(new DataSource
        {
            Id = row.Id,
            Name = row.Name,
            OriginUrl = row.OriginUrl,
            AdapterType = "event-batch",
            AccessMethod = "offline",
            ApprovalStatus = "approved",
            LegalBasis = row.LegalBasis,
            LicenseUrl = row.LicenseUrl,
            Attribution = row.Attribution,
            Owner = row.Owner,
            // Required by the existing moderation policy. The reviewed rights file must
            // support this value; this command never consults or changes robots.txt.
            RobotsPolicy = row.RobotsPolicy,
            ReviewedAt = DateTimeOffset.UtcNow,
            Enabled = false,
            RequestBudget = 0,
            MonthlyCostCap = 0
        });
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return new { SourceId = row.Id, State = "approved-offline" };
    }

    public static async Task<int> RunAsync(string[] args, CancellationToken token)
    {
        try
        {
            if (args is ["validate", var candidatePath, var candidateSha])
            {
                var manifest = ReadManifest(await ReadPinnedAsync(candidatePath, candidateSha, token));
                Console.WriteLine(JsonSerializer.Serialize(new { manifest.Counts, State = "candidates-only" }, JsonOptions));
                return 0;
            }

            if (args.Length != 6 && args.Length != 4)
            {
                throw new ArgumentException("Usage: event-batch validate <file> <sha> | stage <file> <sha> <review> <review-sha> --approve=<review-sha> | register <source> <sha> --approve=<sha>");
            }

            var mode = args[0];
            if ((mode != "stage" || args.Length != 6) && (mode != "register" || args.Length != 4))
            {
                throw new ArgumentException("Invalid event-batch mode or argument count.");
            }
            var expectedApproval = mode == "stage" ? args[4] : args[2];
            if (args[^1] != "--approve=" + expectedApproval)
            {
                throw new InvalidDataException("Exact file approval is required.");
            }

            var bytes = await ReadPinnedAsync(args[1], args[2], token);
            var builder = Host.CreateApplicationBuilder([]);
            builder.Logging.ClearProviders();
            if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Momap")))
            {
                throw new InvalidOperationException("ConnectionStrings:Momap is required.");
            }
            var options = builder.Configuration.GetSection(DataEngineOptions.SectionName).Get<DataEngineOptions>() ?? new DataEngineOptions();
            if (!options.IsValid() || options.Enabled || options.NetworkFetchEnabled)
            {
                throw new InvalidOperationException("Disable the data engine and network acquisition before offline intake.");
            }
            builder.Services.AddSingleton(options);
            builder.Services.AddSingleton<IRawPayloadStore, LocalRawPayloadStore>();
            builder.Services.AddInfrastructure(builder.Configuration);
            using var host = builder.Build();
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MomapDbContext>();
            var publisher = new SnapshotPublisher(db, new LocalSnapshotManifestStorage(options.SnapshotDirectory));
            object result = mode == "register"
                ? await RegisterAsync(db, publisher, Read<ReviewedSource>(bytes), token)
                : await StageAsync(db, scope.ServiceProvider.GetRequiredService<IRawPayloadStore>(), publisher, bytes,
                    Read<Review>(await ReadPinnedAsync(args[3], args[4], token)), DateTimeOffset.UtcNow, token);
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
            return 0;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or InvalidDataException or InvalidOperationException or JsonException or DbUpdateException or Npgsql.NpgsqlException)
        {
            Console.Error.WriteLine($"event-batch refused: {exception.GetType().Name}");
            return 2;
        }
    }

    private static T Read<T>(byte[] bytes) where T : class =>
        bytes.Length is > 0 and <= 1_000_000
            ? JsonSerializer.Deserialize<T>(bytes, JsonOptions) ?? throw new InvalidDataException("JSON object required.")
            : throw new InvalidDataException("Input exceeds the editorial batch limit.");

    private static async Task<byte[]> ReadPinnedAsync(string path, string expected, CancellationToken token)
    {
        await using var input = File.OpenRead(path);
        if (input.Length is <= 0 or > 1_000_000)
        {
            throw new InvalidDataException("Input exceeds the editorial batch limit.");
        }
        var bytes = new byte[(int)input.Length];
        await input.ReadExactlyAsync(bytes, token);
        if (input.ReadByte() != -1 || !string.Equals(Hash(bytes), expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("File SHA-256 mismatch.");
        }
        return bytes;
    }

    private static NormalizedEvent Normalize(Candidate row) => EventNormalizer.Normalize(new ParsedEvent(
        row.ExternalId, row.Title, null, row.SourceUrl, row.StartTime, row.EndTime,
        row.Venue, row.Coordinates.Longitude, row.Coordinates.Latitude));

    private static bool Text(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit && !value.Any(char.IsControl);

    private static bool Https(string? value) =>
        Text(value, 2048) && Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.UserInfo.Length == 0 && uri.HostNameType == UriHostNameType.Dns && uri.IsDefaultPort;

    private static bool LocalTime(string? value, out DateTimeOffset time)
    {
        return DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out time) &&
            Budapest.GetUtcOffset(time) == time.Offset &&
            TimeZoneInfo.ConvertTime(time, Budapest).DateTime == time.DateTime;
    }

    private static bool InPilotCity(string city, Coordinates point) => city switch
    {
        "Budapest" => point.Longitude is >= 18.90 and <= 19.35 && point.Latitude is >= 47.32 and <= 47.65,
        "Debrecen" => point.Longitude is >= 21.48 and <= 21.76 && point.Latitude is >= 47.43 and <= 47.66,
        _ => false
    };
}
