using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Publication;

public sealed class SnapshotPublisher(
    MomapDbContext db,
    ISnapshotManifestStorage storage)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SnapshotPublishResult> PublishAsync(
        DateTimeOffset publishedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquirePublicationLockAsync(cancellationToken);
        var result = await PublishInTransactionAsync(publishedAt, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    internal async Task<SnapshotPublishResult> PublishInTransactionAsync(
        DateTimeOffset publishedAt, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Publication requires a transaction and its publication lock.");
        }

        var version = $"{publishedAt.ToUniversalTime():yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
        var poiRows = await (
            from poi in db.Pois.AsNoTracking()
            join provenance in db.PoiSources.AsNoTracking() on poi.Id equals provenance.PoiId
            join source in db.DataSources.AsNoTracking() on provenance.SourceId equals source.Id
            where poi.LifecycleStatus == "published" &&
                (poi.Category == "attraction" || poi.Category == "nature" || poi.Category == "other") &&
                poi.PublishedAt != null &&
                poi.SourceQuality >= 0.7m &&
                source.ApprovalStatus == "approved" &&
                !string.IsNullOrWhiteSpace(provenance.LicenseRef) &&
                !string.IsNullOrWhiteSpace(source.Attribution)
            orderby poi.Id, provenance.Id
            select new
            {
                poi.Id,
                poi.Name,
                poi.Description,
                poi.Category,
                poi.Location,
                poi.CountyId,
                SourceId = source.Id,
                SourceName = source.Name,
                Attribution = source.Attribution,
                provenance.LicenseRef,
                provenance.Url
            })
            .ToListAsync(cancellationToken);

        var eventRows = await (
            from occurrence in db.EventOccurrences.AsNoTracking()
            join item in db.Events.AsNoTracking() on occurrence.EventId equals item.Id
            join provenance in db.EventSources.AsNoTracking() on item.Id equals provenance.EventId
            join source in db.DataSources.AsNoTracking() on provenance.SourceId equals source.Id
            where item.ModerationStatus == "approved" &&
                item.CanonicalStatus == "active" &&
                occurrence.Status == "scheduled" &&
                occurrence.PublishedAt != null &&
                (occurrence.EndAt ?? occurrence.StartAt.AddHours(4)) >= publishedAt &&
            (provenance.OccurrenceId == null || provenance.OccurrenceId == occurrence.Id) &&
                source.ApprovalStatus == "approved" &&
                !string.IsNullOrWhiteSpace(provenance.LicenseRef) &&
                !string.IsNullOrWhiteSpace(source.Attribution)
            orderby item.Id, occurrence.StartAt, occurrence.Id, provenance.Id
            select new
            {
                item.Id,
                item.CanonicalTitle,
                item.Description,
                item.Category,
                OccurrenceId = occurrence.Id,
                occurrence.StartAt,
                occurrence.EndAt,
                occurrence.Timezone,
                occurrence.Location,
                occurrence.CountyId,
                SourceId = source.Id,
                SourceName = source.Name,
                Attribution = source.Attribution,
                provenance.LicenseRef,
                Url = provenance.Url ?? source.OriginUrl
            })
            .ToListAsync(cancellationToken);

        var manifest = new SnapshotManifest(
            version,
            publishedAt.ToUniversalTime(),
            poiRows.GroupBy(item => item.Id).Select(group =>
            {
                var item = group.First();
                return new SnapshotPoi(
                    item.Id,
                    item.Name,
                    item.Description,
                    item.Category,
                    item.Location.AsText(),
                    item.CountyId,
                    group.Select(source => new SnapshotProvenance(
                        source.SourceId,
                        source.SourceName,
                        source.Attribution!,
                        source.LicenseRef,
                        source.Url)).ToArray());
            }).ToArray(),
            eventRows.GroupBy(item => item.OccurrenceId).Select(group =>
            {
                var item = group.First();
                return new SnapshotEvent(
                    item.Id,
                    item.CanonicalTitle,
                    item.Description,
                    item.Category,
                    item.OccurrenceId,
                    item.StartAt,
                    item.EndAt,
                    item.Timezone,
                    item.Location.AsText(),
                    item.CountyId,
                    group.Select(source => new SnapshotProvenance(
                        source.SourceId,
                        source.SourceName,
                        source.Attribution!,
                        source.LicenseRef,
                        source.Url)).ToArray());
            }).ToArray());
        var content = JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions);
        var checksum = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        var manifestKey = await storage.PutAsync(
            $"snapshots/{version}.json",
            content,
            cancellationToken);

        await RetirePublishedSnapshotAsync(cancellationToken);

        var snapshot = new SnapshotVersion
        {
            Id = Guid.NewGuid(),
            Version = version,
            State = "published",
            CreatedAt = publishedAt,
            PublishedAt = publishedAt,
            ManifestKey = manifestKey,
            Checksum = checksum,
            RecordCount = manifest.Pois.Count + manifest.Events.Count
        };
        db.SnapshotVersions.Add(snapshot);
        db.SnapshotItems.AddRange(
            manifest.Pois.Select(item => new SnapshotItem
            {
                SnapshotId = snapshot.Id,
                EntityKind = "poi",
                EntityId = item.Id
            }).Concat(manifest.Events.Select(item => new SnapshotItem
            {
                SnapshotId = snapshot.Id,
                EntityKind = "event_occurrence",
                EntityId = item.OccurrenceId
            })));
        await db.SaveChangesAsync(cancellationToken);

        return new SnapshotPublishResult(version, manifestKey, checksum, snapshot.RecordCount);
    }

    public async Task<string> RollbackAsync(Guid snapshotId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquirePublicationLockAsync(cancellationToken);

        var target = await db.SnapshotVersions.SingleOrDefaultAsync(
            item => item.Id == snapshotId && item.State == "retired",
            cancellationToken);
        if (target?.ManifestKey is null || target.Checksum is null)
        {
            throw new InvalidOperationException("Rollback target is not a retained snapshot.");
        }

        var content = await storage.GetAsync(target.ManifestKey, cancellationToken);
        if (content is null ||
            !CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(target.Checksum),
                SHA256.HashData(content)))
        {
            throw new InvalidDataException("Rollback manifest is missing or its checksum is invalid.");
        }

        await RetirePublishedSnapshotAsync(cancellationToken);

        target.State = "published";
        target.PublishedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return target.Version;
    }

    private async Task RetirePublishedSnapshotAsync(CancellationToken cancellationToken)
    {
        var current = await db.SnapshotVersions.SingleOrDefaultAsync(
            item => item.State == "published",
            cancellationToken);
        if (current is not null)
        {
            // PostgreSQL checks the partial unique index before the replacement can be published.
            // Keep both writes inside the same transaction so readers only see the committed switch.
            current.State = "retired";
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    internal async Task AcquirePublicationLockAsync(CancellationToken cancellationToken)
    {
        var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT pg_advisory_xact_lock(917201, 5)";
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        await using (command)
        {
            await command.ExecuteScalarAsync(cancellationToken);
        }
    }
}

public sealed record SnapshotPublishResult(
    string Version,
    string ManifestKey,
    string Checksum,
    long RecordCount);

public sealed record SnapshotManifest(
    string Version,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SnapshotPoi> Pois,
    IReadOnlyList<SnapshotEvent> Events);

public sealed record SnapshotPoi(
    Guid Id,
    string Name,
    string? Description,
    string Category,
    string GeometryWkt,
    string CountyId,
    IReadOnlyList<SnapshotProvenance> Sources);

public sealed record SnapshotEvent(
    Guid Id,
    string Title,
    string? Description,
    string Category,
    Guid OccurrenceId,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    string Timezone,
    string GeometryWkt,
    string CountyId,
    IReadOnlyList<SnapshotProvenance> Sources);

public sealed record SnapshotProvenance(
    Guid SourceId,
    string SourceName,
    string Attribution,
    string LicenseRef,
    string? SourceUrl);
