using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Momap.DataEngine.Ingestion;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Momap.DataEngine.Publication;

public sealed class EventQualityService(MomapDbContext db)
{
    private static readonly string[] ModeratorRoles = ["moderator", "system_admin"];
    private static readonly GeometryFactory GeometryFactory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public async Task<int> QueuePendingAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquireLockAsync(cancellationToken);

        var queuedIds = await db.ReviewQueue.AsNoTracking()
            .Where(item => item.EntityKind == "staging_record" && item.DecidedAt == null)
            .Select(item => item.EntityId)
            .ToListAsync(cancellationToken);
        var pending = await db.StagingRecords
            .Where(item => item.RecordType == "event" && item.Status == "pending" && !queuedIds.Contains(item.Id))
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        var normalized = pending.ToDictionary(
            item => item.Id,
            item => JsonSerializer.Deserialize<NormalizedEvent>(item.NormalizedJson.RootElement.GetRawText())
                ?? throw new InvalidDataException($"Staging record {item.Id} has invalid normalized event data."));
        var searchable = normalized.Values.Where(IsPublishableNormalizedEvent)
            .Select(candidate => candidate.StartsAt!.Value.ToUniversalTime()).ToArray();
        var existing = searchable.Length == 0
            ? []
            : await FindExistingCandidatesAsync(searchable.Min(), searchable.Max(), cancellationToken);

        var queueItems = new List<ReviewQueueItem>();
        for (var index = 0; index < pending.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var staging = pending[index];
            var candidate = normalized[staging.Id];
            var publishable = IsPublishableNormalizedEvent(candidate);
            var reasons = new List<string> { "moderation_required" };
            if (staging.QualityScore < 0.7m)
            {
                reasons.Add("quality_below_publish_threshold");
            }

            if (!publishable)
            {
                reasons.Add("invalid_normalized_event");
            }

            foreach (var existingEvent in existing)
            {
                if (publishable && IsPossibleDuplicate(candidate, existingEvent))
                {
                    reasons.Add($"possible_duplicate:{existingEvent.EventId:N}");
                }
            }

            for (var otherIndex = 0; otherIndex < pending.Count; otherIndex++)
            {
                if (index == otherIndex)
                {
                    continue;
                }

                var otherStaging = pending[otherIndex];
                if (IsPublishableNormalizedEvent(candidate) &&
                    IsPublishableNormalizedEvent(normalized[otherStaging.Id]) &&
                    IsPossibleDuplicate(candidate, normalized[otherStaging.Id]))
                {
                    reasons.Add($"possible_duplicate_staging:{otherStaging.Id:N}");
                }
            }

            queueItems.Add(new ReviewQueueItem
            {
                Id = Guid.NewGuid(),
                EntityKind = "staging_record",
                EntityId = staging.Id,
                ReasonCodes = JsonDocument.Parse(JsonSerializer.Serialize(reasons.Distinct())),
                Priority = (int)Math.Round(staging.QualityScore * 100),
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        db.ReviewQueue.AddRange(queueItems);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return queueItems.Count;
    }

    public async Task<EventModerationResult> DecideAsync(
        Guid stagingRecordId,
        Guid moderatorId,
        string decision,
        DateTimeOffset decidedAt,
        CancellationToken cancellationToken,
        Guid? mergeTargetEventId = null)
    {
        if (decision is not ("approve" or "approve_as_new" or "merge" or "add_occurrence" or "reject"))
        {
            throw new ArgumentOutOfRangeException(nameof(decision), "Unsupported moderation decision.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquireLockAsync(cancellationToken);
        await EnsureModeratorAsync(moderatorId, cancellationToken);

        var queueItem = await db.ReviewQueue.SingleOrDefaultAsync(
            item => item.EntityKind == "staging_record" &&
                item.EntityId == stagingRecordId &&
                item.DecidedAt == null,
            cancellationToken)
            ?? throw new InvalidOperationException("Staging record is not waiting for moderation.");
        var staging = await db.StagingRecords.SingleOrDefaultAsync(
            item => item.Id == stagingRecordId && item.Status == "pending",
            cancellationToken)
            ?? throw new InvalidOperationException("Staging record is no longer pending.");
        var normalized = JsonSerializer.Deserialize<NormalizedEvent>(
            staging.NormalizedJson.RootElement.GetRawText())
            ?? throw new InvalidDataException("Staging record contains invalid normalized event data.");
        var reasons = queueItem.ReasonCodes.RootElement.Deserialize<string[]>() ?? [];
        var hasPossibleDuplicate = reasons.Any(reason =>
            reason.StartsWith("possible_duplicate:", StringComparison.Ordinal) ||
            reason.StartsWith("possible_duplicate_staging:", StringComparison.Ordinal));
        if (decision == "approve" && hasPossibleDuplicate)
        {
            throw new InvalidOperationException("Possible duplicates require an explicit approve_as_new decision.");
        }
        if (decision == "merge" &&
            (mergeTargetEventId is null ||
                !reasons.Contains($"possible_duplicate:{mergeTargetEventId.Value:N}", StringComparer.Ordinal)))
        {
            throw new InvalidOperationException("Merge target must be an identified duplicate candidate.");
        }
        if (decision == "add_occurrence" && mergeTargetEventId is null)
        {
            throw new InvalidOperationException("An approved event must be selected for the new occurrence.");
        }
        if (decision is not ("merge" or "add_occurrence") && mergeTargetEventId is not null)
        {
            throw new ArgumentException("Only merge or add_occurrence may specify a target event.", nameof(mergeTargetEventId));
        }

        if (decision == "reject")
        {
            queueItem.DecidedAt = decidedAt;
            queueItem.ReviewerId = moderatorId;
            queueItem.Decision = decision;
            staging.Status = "rejected";
            db.AuditLogs.Add(CreateModerationAudit(moderatorId, staging, decision, decidedAt, Hash("rejected")));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new EventModerationResult(staging.Id, null, null, decision);
        }

        if (staging.QualityScore < 0.7m ||
            normalized.ReasonCodes.Count != 0 ||
            !IsPublishableNormalizedEvent(normalized))
        {
            throw new InvalidOperationException("Low-quality or quarantined records cannot be published.");
        }

        var run = await db.ScrapeRuns.SingleAsync(item => item.Id == staging.RunId, cancellationToken);
        var source = await db.DataSources.SingleAsync(item => item.Id == run.SourceId, cancellationToken);
        if (source.ApprovalStatus != "approved" ||
            string.IsNullOrWhiteSpace(source.LegalBasis) ||
            string.IsNullOrWhiteSpace(source.LicenseUrl) ||
            string.IsNullOrWhiteSpace(source.Attribution) ||
            string.IsNullOrWhiteSpace(source.Owner) ||
            (source.AccessMethod != "fixture" &&
                !string.Equals(source.RobotsPolicy, "allowed", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Source approval, licensing, attribution, or robots policy is incomplete.");
        }

        var existingSourceIdentity = await db.EventSources.AnyAsync(
            item => item.SourceId == source.Id &&
                normalized.ExternalId != null &&
                item.ExternalId == normalized.ExternalId,
            cancellationToken);
        if (existingSourceIdentity)
        {
            throw new InvalidOperationException("This source identity is already attached to an event.");
        }
        if (mergeTargetEventId is not null &&
            !await db.Events.AnyAsync(
                item => item.Id == mergeTargetEventId &&
                    item.CanonicalStatus == "active" &&
                    item.ModerationStatus == "approved",
                cancellationToken))
        {
            throw new InvalidOperationException("Merge target is no longer an active approved event.");
        }

        var location = GeometryFactory.CreatePoint(new Coordinate(
            normalized.Longitude!.Value,
            normalized.Latitude!.Value));
        var countyId = await db.Counties.AsNoTracking()
            .Where(county => county.Geometry.Contains(location))
            .OrderBy(county => county.Id)
            .Select(county => county.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (countyId is null)
        {
            throw new InvalidOperationException("Event location does not map to a known county.");
        }

        var eventId = mergeTargetEventId ?? Guid.NewGuid();
        var existingOccurrenceId = decision == "merge"
            ? await FindMatchingOccurrenceAsync(eventId, normalized, cancellationToken)
            : null;
        var occurrenceId = existingOccurrenceId ?? Guid.NewGuid();
        queueItem.DecidedAt = decidedAt;
        queueItem.ReviewerId = moderatorId;
        queueItem.Decision = decision;
        db.AuditLogs.Add(CreateModerationAudit(
            moderatorId,
            staging,
            decision,
            decidedAt,
            Hash($"{eventId:N}|{occurrenceId:N}|{staging.Fingerprint}")));
        if (decision is "approve" or "approve_as_new")
        {
            db.Events.Add(new MomapEvent
            {
                Id = eventId,
                CanonicalTitle = normalized.Title,
                NormalizedTitle = normalized.NormalizedTitle,
                Description = normalized.Description,
                Category = "uncategorized",
                CanonicalStatus = "active",
                ModerationStatus = "approved",
                CreatedAt = decidedAt,
                UpdatedAt = decidedAt,
                Version = 1
            });
        }

        if (existingOccurrenceId is null)
        {
            db.EventOccurrences.Add(new EventOccurrence
            {
                Id = occurrenceId,
                EventId = eventId,
                StartAt = normalized.StartsAt!.Value,
                EndAt = normalized.EndsAt,
                Timezone = normalized.StartsAt.Value.Offset == TimeSpan.Zero
                    ? "UTC"
                    : $"UTC{normalized.StartsAt.Value:zzz}",
                Location = location,
                CountyId = countyId,
                Status = "scheduled",
                PublishedAt = decidedAt,
                SourceVerifiedAt = decidedAt
            });
        }

        db.EventSources.Add(new EventSource
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            OccurrenceId = occurrenceId,
            SourceId = source.Id,
            ExternalId = normalized.ExternalId,
            Url = normalized.Url,
            ContentHash = staging.Fingerprint,
            FirstSeen = decidedAt,
            LastSeen = decidedAt,
            Confidence = staging.QualityScore,
            LicenseRef = source.LicenseUrl
        });
        staging.Status = "published";
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new EventModerationResult(staging.Id, eventId, occurrenceId, decision);
    }

    public async Task<int> ExpireEventsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquireLockAsync(cancellationToken);
        var expired = await db.EventOccurrences
            .Where(item => item.Status == "scheduled" &&
                (item.EndAt ?? item.StartAt.AddHours(4)) < now)
            .ToListAsync(cancellationToken);
        if (expired.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        foreach (var occurrence in expired)
        {
            occurrence.Status = "expired";
            occurrence.PublishedAt = null;
        }

        var eventIds = expired.Select(item => item.EventId).Distinct().ToArray();
        var activeEventIds = await db.EventOccurrences
            .Where(item => eventIds.Contains(item.EventId) &&
                item.Status == "scheduled" &&
                (item.EndAt ?? item.StartAt.AddHours(4)) >= now)
            .Select(item => item.EventId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var activeIdSet = activeEventIds.ToHashSet();
        var expiredEvents = await db.Events
            .Where(item => eventIds.Contains(item.Id) && item.CanonicalStatus == "active")
            .ToListAsync(cancellationToken);
        foreach (var item in expiredEvents.Where(item => !activeIdSet.Contains(item.Id)))
        {
            item.CanonicalStatus = "expired";
            item.UpdatedAt = now;
        }

        db.AuditLogs.AddRange(expired.Select(item => new AuditLog
        {
            Id = Guid.NewGuid(),
            Action = "event_occurrence_expired",
            EntityKind = "event_occurrence",
            EntityId = item.Id,
            BeforeHash = Hash("scheduled"),
            AfterHash = Hash("expired"),
            OccurredAt = now,
            CorrelationId = Guid.NewGuid().ToString("N")
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return expired.Count;
    }

    public async Task<int> MarkStaleOccurrencesAsync(
        DateTimeOffset now,
        TimeSpan maximumVerificationAge,
        CancellationToken cancellationToken)
    {
        if (maximumVerificationAge <= TimeSpan.Zero || maximumVerificationAge > TimeSpan.FromDays(365))
        {
            throw new ArgumentOutOfRangeException(nameof(maximumVerificationAge));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquireLockAsync(cancellationToken);
        var staleBefore = now - maximumVerificationAge;
        var stale = await db.EventOccurrences
            .Where(item => item.Status == "scheduled" &&
                item.PublishedAt != null &&
                item.StartAt >= now &&
                (item.SourceVerifiedAt == null || item.SourceVerifiedAt < staleBefore))
            .ToListAsync(cancellationToken);
        foreach (var occurrence in stale)
        {
            occurrence.Status = "stale";
            occurrence.PublishedAt = null;
        }

        db.AuditLogs.AddRange(stale.Select(item => new AuditLog
        {
            Id = Guid.NewGuid(),
            Action = "event_occurrence_marked_stale",
            EntityKind = "event_occurrence",
            EntityId = item.Id,
            BeforeHash = Hash("scheduled"),
            AfterHash = Hash("stale"),
            OccurredAt = now,
            CorrelationId = Guid.NewGuid().ToString("N")
        }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return stale.Count;
    }

    public async Task SetOccurrenceStatusAsync(
        Guid occurrenceId,
        Guid moderatorId,
        string status,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken)
    {
        if (status is not ("cancelled" or "postponed" or "invalid"))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Unsupported occurrence lifecycle status.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);
        await AcquireLockAsync(cancellationToken);
        await EnsureModeratorAsync(moderatorId, cancellationToken);
        var occurrence = await db.EventOccurrences.SingleOrDefaultAsync(
            item => item.Id == occurrenceId,
            cancellationToken)
            ?? throw new KeyNotFoundException("Event occurrence was not found.");
        var previousStatus = occurrence.Status;
        occurrence.Status = status;
        occurrence.PublishedAt = null;
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = moderatorId,
            Action = $"event_occurrence_{status}",
            EntityKind = "event_occurrence",
            EntityId = occurrence.Id,
            BeforeHash = Hash(previousStatus),
            AfterHash = Hash(status),
            OccurredAt = changedAt,
            CorrelationId = Guid.NewGuid().ToString("N")
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureModeratorAsync(Guid moderatorId, CancellationToken cancellationToken)
    {
        var isModerator = await db.Users.AnyAsync(
            user => user.Id == moderatorId &&
                user.Status == "active" &&
                db.Memberships.Any(membership =>
                    membership.UserId == user.Id &&
                    membership.Status == "active" &&
                    ModeratorRoles.Contains(membership.Role)),
            cancellationToken);
        if (!isModerator)
        {
            throw new UnauthorizedAccessException("An active moderator or system_admin membership is required.");
        }
    }

    private async Task<Guid?> FindMatchingOccurrenceAsync(
        Guid eventId,
        NormalizedEvent candidate,
        CancellationToken cancellationToken)
    {
        var occurrences = await db.EventOccurrences.AsNoTracking()
            .Where(item => item.EventId == eventId && item.Status == "scheduled")
            .Select(item => new
            {
                item.Id,
                item.StartAt,
                Longitude = item.Location.X,
                Latitude = item.Location.Y
            })
            .ToListAsync(cancellationToken);
        return occurrences
            .Where(item =>
                Math.Abs((candidate.StartsAt!.Value - item.StartAt).TotalHours) <= 48 &&
                HaversineMeters(
                    candidate.Longitude!.Value,
                    candidate.Latitude!.Value,
                    item.Longitude,
                    item.Latitude) <= 350)
            .OrderBy(item => Math.Abs((candidate.StartsAt!.Value - item.StartAt).TotalSeconds))
            .Select(item => (Guid?)item.Id)
            .FirstOrDefault();
    }

    private async Task AcquireLockAsync(CancellationToken cancellationToken)
    {
        var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT pg_advisory_xact_lock(917201, 6)";
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        await using (command)
        {
            await command.ExecuteScalarAsync(cancellationToken);
        }
    }

    private async Task<List<EventCandidate>> FindExistingCandidatesAsync(
        DateTimeOffset first, DateTimeOffset last, CancellationToken cancellationToken)
    {
        var window = TimeSpan.FromHours(48);
        var lower = first < DateTimeOffset.MinValue + window ? DateTimeOffset.MinValue : first - window;
        var upper = last > DateTimeOffset.MaxValue - window ? DateTimeOffset.MaxValue : last + window;
        return await (
            from item in db.Events.AsNoTracking()
            join occurrence in db.EventOccurrences.AsNoTracking() on item.Id equals occurrence.EventId
            where item.CanonicalStatus == "active" && item.ModerationStatus == "approved" &&
                (occurrence.Status == "scheduled" || occurrence.Status == "postponed") &&
                occurrence.StartAt >= lower && occurrence.StartAt <= upper
            select new EventCandidate(item.Id, item.NormalizedTitle, occurrence.StartAt, occurrence.Location.X, occurrence.Location.Y))
            .ToListAsync(cancellationToken);
    }

    private static bool IsPossibleDuplicate(NormalizedEvent candidate, EventCandidate existing) =>
        IsPossibleDuplicate(candidate, existing.NormalizedTitle, existing.StartsAt, existing.Longitude, existing.Latitude);

    private static bool IsPossibleDuplicate(NormalizedEvent first, NormalizedEvent second) =>
        IsPossibleDuplicate(first, second.NormalizedTitle, second.StartsAt!.Value, second.Longitude!.Value, second.Latitude!.Value);

    private static bool IsPossibleDuplicate(
        NormalizedEvent candidate, string title, DateTimeOffset startsAt, double longitude, double latitude) =>
        !string.IsNullOrWhiteSpace(candidate.NormalizedTitle) && !string.IsNullOrWhiteSpace(title) &&
        Math.Abs((candidate.StartsAt!.Value - startsAt).TotalHours) <= 48 &&
        HaversineMeters(candidate.Longitude!.Value, candidate.Latitude!.Value, longitude, latitude) <= 350 &&
        Similarity(candidate.NormalizedTitle, title) >= 0.86;

    private static double Similarity(string first, string second)
    {
        if (first == second)
        {
            return 1;
        }

        if (first.Length == 0 || second.Length == 0)
        {
            return 0;
        }

        var previous = Enumerable.Range(0, second.Length + 1).ToArray();
        var current = new int[second.Length + 1];
        for (var firstIndex = 1; firstIndex <= first.Length; firstIndex++)
        {
            current[0] = firstIndex;
            for (var secondIndex = 1; secondIndex <= second.Length; secondIndex++)
            {
                var substitutionCost = first[firstIndex - 1] == second[secondIndex - 1] ? 0 : 1;
                current[secondIndex] = Math.Min(
                    Math.Min(current[secondIndex - 1] + 1, previous[secondIndex] + 1),
                    previous[secondIndex - 1] + substitutionCost);
            }

            (previous, current) = (current, previous);
        }

        return 1 - (double)previous[second.Length] / Math.Max(first.Length, second.Length);
    }

    private static double HaversineMeters(double firstLongitude, double firstLatitude, double secondLongitude, double secondLatitude)
    {
        const double earthRadiusMeters = 6_371_000;
        var latitudeDelta = DegreesToRadians(secondLatitude - firstLatitude);
        var longitudeDelta = DegreesToRadians(secondLongitude - firstLongitude);
        var value = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2) +
            Math.Cos(DegreesToRadians(firstLatitude)) *
            Math.Cos(DegreesToRadians(secondLatitude)) *
            Math.Sin(longitudeDelta / 2) *
            Math.Sin(longitudeDelta / 2);
        return 2 * earthRadiusMeters * Math.Atan2(Math.Sqrt(value), Math.Sqrt(1 - value));
    }

    private static double DegreesToRadians(double value) => value * Math.PI / 180;

    private static bool IsPublishableNormalizedEvent(NormalizedEvent item) =>
        !string.IsNullOrWhiteSpace(item.Title) &&
        !string.IsNullOrWhiteSpace(item.NormalizedTitle) &&
        item.StartsAt is not null &&
        item.Longitude is >= -180 and <= 180 &&
        item.Latitude is >= -90 and <= 90 &&
        (item.EndsAt is null || item.EndsAt.Value >= item.StartsAt.Value);

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static AuditLog CreateModerationAudit(
        Guid moderatorId,
        StagingRecord staging,
        string decision,
        DateTimeOffset occurredAt,
        string afterHash) => new()
        {
            Id = Guid.NewGuid(),
            ActorId = moderatorId,
            Action = $"event_staging_{decision}",
            EntityKind = "staging_record",
            EntityId = staging.Id,
            BeforeHash = staging.Fingerprint,
            AfterHash = afterHash,
            OccurredAt = occurredAt,
            CorrelationId = Guid.NewGuid().ToString("N")
        };

    private sealed record EventCandidate(
        Guid EventId,
        string NormalizedTitle,
        DateTimeOffset StartsAt,
        double Longitude,
        double Latitude);
}

public sealed record EventModerationResult(
    Guid StagingRecordId,
    Guid? EventId,
    Guid? OccurrenceId,
    string Decision);
