using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Persistence;
using Momap.DataEngine.Publication;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Npgsql;

namespace Momap.IntegrationTests;

[Collection("PostGIS")]
public sealed class DatabaseMigrationTests(PostgisDatabaseFixture fixture)
{
    private static readonly GeometryFactory GeometryFactory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    [Fact]
    public async Task Postgres_source_gate_excludes_other_workers_and_releases_on_dispose()
    {
        await using var firstDb = new MomapDbContext(fixture.Options);
        await using var competingDb = new MomapDbContext(fixture.Options);
        var firstWorker = new PostgresSourceRunGate(firstDb);
        var secondWorker = new PostgresSourceRunGate(competingDb);
        var source = Guid.NewGuid();
        var lease = await firstWorker.TryAcquireAsync(source, CancellationToken.None);
        Assert.NotNull(lease);

        await using (lease)
        {
            Assert.Null(await secondWorker.TryAcquireAsync(source, CancellationToken.None));
            await using var otherSource = await secondWorker.TryAcquireAsync(Guid.NewGuid(), CancellationToken.None);
            Assert.NotNull(otherSource);
        }

        await using var reclaimed = await secondWorker.TryAcquireAsync(source, CancellationToken.None);
        Assert.NotNull(reclaimed);
    }

    [Fact]
    public async Task Migration_and_seed_are_repeatable_without_changing_fixture_counts()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var countsBefore = await ReadCountsAsync(context);
        await context.Database.MigrateAsync();
        await SyntheticFixtureSeeder.SeedAsync(context);
        var countsAfter = await ReadCountsAsync(context);

        var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
        Assert.Equal(context.Database.GetMigrations().ToArray(), appliedMigrations.ToArray());
        Assert.Contains("20261221205729_Phase02AdministrativeImportHistory", appliedMigrations);
        Assert.Equal(countsBefore, countsAfter);
        Assert.Equal(20, await context.Counties.CountAsync());
        Assert.Equal(2, await context.Settlements.CountAsync());
        Assert.Equal(2, await context.Pois.CountAsync());
        Assert.Contains(
            await context.Settlements.Select(item => item.Name).ToListAsync(),
            name => name == "Synthetic Budapest test settlement");
        Assert.Contains(
            await context.Settlements.Select(item => item.Name).ToListAsync(),
            name => name == "Synthetic Debrecen test settlement");
        Assert.Contains(
            await context.EventOccurrences.Select(item => item.Id).ToListAsync(),
            id => id == Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070305"));
        Assert.False(await context.DataSources.AnyAsync(source => source.Enabled));
    }

    [Fact]
    public async Task Migration_installs_postgis_and_spatial_gist_indexes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var postgisVersion = await ScalarAsync<string>(
            context,
            "SELECT extversion AS \"Value\" FROM pg_extension WHERE extname = 'postgis'");
        var gistIndexes = await ScalarAsync<int>(
            context,
            """
            SELECT COUNT(*)::integer AS "Value"
            FROM pg_indexes
            WHERE schemaname = current_schema()
              AND tablename IN ('counties', 'pois', 'event_occurrences')
              AND indexdef ILIKE '%USING gist%'
            """);

        Assert.False(string.IsNullOrWhiteSpace(postgisVersion));
        Assert.Equal(3, gistIndexes);
    }

    [Fact]
    public async Task Spatial_query_uses_longitude_then_latitude_for_srid_4326()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var point = GeometryFactory.CreatePoint(new Coordinate(19.1, 47.5));

        var countyId = await context.Counties
            .Where(county => county.Geometry.Contains(point))
            .Select(county => county.Id)
            .SingleAsync();

        Assert.Equal("fixture-county-01", countyId);

        var secondPoint = GeometryFactory.CreatePoint(new Coordinate(21.6, 47.5));
        var secondCountyId = await context.Counties
            .Where(county => county.Geometry.Contains(secondPoint))
            .Select(county => county.Id)
            .SingleAsync();

        Assert.Equal("fixture-county-02", secondCountyId);
    }

    [Fact]
    public async Task Published_poi_viewport_query_can_use_the_spatial_gist_index()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var connection = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync();

        try
        {
            await using (var disableSequentialScan = connection.CreateCommand())
            {
                disableSequentialScan.CommandText = "SET enable_seqscan = off";
                await disableSequentialScan.ExecuteNonQueryAsync();
            }

            await using var explain = connection.CreateCommand();
            explain.CommandText = """
                EXPLAIN (COSTS OFF)
                SELECT id
                FROM pois
                WHERE lifecycle_status = 'published'
                  AND published_at IS NOT NULL
                  AND ST_Intersects(location, ST_MakeEnvelope(19, 47.4, 19.2, 47.6, 4326))
                """;
            await using var reader = await explain.ExecuteReaderAsync();
            var plan = new List<string>();
            while (await reader.ReadAsync())
            {
                plan.Add(reader.GetString(0));
            }

            Assert.Contains("ix_pois_location_gist", string.Join(Environment.NewLine, plan));
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    [Fact]
    public async Task Database_rejects_missing_county_foreign_key_and_invalid_occurrence_time()
    {
        await using var context = new MomapDbContext(fixture.Options);
        context.Settlements.Add(new Settlement
        {
            Id = Guid.NewGuid(),
            CountyId = "missing-county",
            Name = "Invalid settlement",
            NormalizedName = "invalid settlement",
            Centroid = GeometryFactory.CreatePoint(new Coordinate(16.1, 45.1))
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        var startAt = new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
        context.EventOccurrences.Add(new EventOccurrence
        {
            Id = Guid.NewGuid(),
            EventId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070304"),
            StartAt = startAt,
            EndAt = startAt.AddMinutes(-1),
            Timezone = "UTC",
            Location = GeometryFactory.CreatePoint(new Coordinate(16.1, 45.1)),
            CountyId = "fixture-county-01",
            Status = "scheduled"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        var occurrenceIds = await context.EventOccurrences.Select(item => item.Id).ToListAsync();
        Assert.Contains(Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070305"), occurrenceIds);
        Assert.Contains(Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070306"), occurrenceIds);
    }

    [Fact]
    public async Task Database_rejects_enabling_a_source_without_approval()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var source = await context.DataSources.SingleAsync(
            item => item.Id == Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301"));
        source.Enabled = true;

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        Assert.False(await context.DataSources.Where(item => item.Id == source.Id)
            .Select(item => item.Enabled)
            .SingleAsync());
    }

    [Fact]
    public async Task Concurrent_scrape_runs_cannot_claim_the_same_source_window_twice()
    {
        var sourceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301");
        var idempotencyKey = "fixture-idempotency-window";
        idempotencyKey = $"{idempotencyKey}-{Guid.NewGuid():N}";
        await using var firstContext = new MomapDbContext(fixture.Options);
        await using var secondContext = new MomapDbContext(fixture.Options);
        var firstSave = SaveRunAsync(firstContext, CreateRun(Guid.NewGuid(), sourceId, idempotencyKey));
        var secondSave = SaveRunAsync(secondContext, CreateRun(Guid.NewGuid(), sourceId, idempotencyKey));
        var outcomes = await Task.WhenAll(firstSave, secondSave);

        Assert.Single(outcomes, saved => saved);
        Assert.Equal(
            1,
            await firstContext.ScrapeRuns.CountAsync(run =>
                run.SourceId == sourceId && run.IdempotencyKey == idempotencyKey));
    }

    [Fact]
    public async Task Concurrent_pending_staging_records_cannot_publish_the_same_fingerprint_twice()
    {
        var sourceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301");
        var fingerprint = "shared-fixture-fingerprint";
        var firstRun = CreateRun(Guid.NewGuid(), sourceId, $"stage-race-one-{Guid.NewGuid():N}");
        var secondRun = CreateRun(Guid.NewGuid(), sourceId, $"stage-race-two-{Guid.NewGuid():N}");
        await using (var seedContext = new MomapDbContext(fixture.Options))
        {
            seedContext.ScrapeRuns.AddRange(firstRun, secondRun);
            await seedContext.SaveChangesAsync();
        }

        await using var firstContext = new MomapDbContext(fixture.Options);
        await using var secondContext = new MomapDbContext(fixture.Options);
        var firstSave = SaveStagingRecordAsync(firstContext, CreateStagingRecord(firstRun.Id, fingerprint));
        var secondSave = SaveStagingRecordAsync(secondContext, CreateStagingRecord(secondRun.Id, fingerprint));
        var outcomes = await Task.WhenAll(firstSave, secondSave);

        Assert.Single(outcomes, saved => saved);
        await using var verifyContext = new MomapDbContext(fixture.Options);
        Assert.Equal(1, await verifyContext.StagingRecords.CountAsync(record => record.Fingerprint == fingerprint));
    }

    [Fact]
    public async Task Source_monthly_request_and_cost_budgets_are_enforced()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var source = new DataSource
        {
            Id = Guid.NewGuid(),
            Name = "Synthetic budget test source",
            OriginUrl = "https://events.example.test/feed",
            AdapterType = "api",
            AccessMethod = "https",
            ApprovalStatus = "approved",
            RequestBudget = 2,
            MonthlyCostCap = 2,
            Enabled = false,
            Owner = "tests"
        };
        context.DataSources.Add(source);
        context.ScrapeRuns.AddRange(
            CreateRun(Guid.NewGuid(), source.Id, "budget-run-one", costEstimate: 1),
            CreateRun(Guid.NewGuid(), source.Id, "budget-run-two", costEstimate: 1));
        await context.SaveChangesAsync();

        var store = new EfIngestionStore(context);
        var month = new DateTimeOffset(2026, 8, 15, 0, 0, 0, TimeSpan.Zero);
        Assert.False(await store.IsWithinBudgetAsync(source, month, CancellationToken.None));

        source.RequestBudget = 3;
        source.MonthlyCostCap = 1;
        await context.SaveChangesAsync();
        Assert.False(await store.IsWithinBudgetAsync(source, month, CancellationToken.None));

        source.MonthlyCostCap = 2;
        await context.SaveChangesAsync();
        Assert.True(await store.IsWithinBudgetAsync(source, month, CancellationToken.None));
    }

    [Fact]
    public async Task Source_health_reports_completed_runs_and_ignores_pending_attempts()
    {
        await using var db = new MomapDbContext(fixture.Options);
        var source = new DataSource
        {
            Id = Guid.NewGuid(),
            Name = "Synthetic health source",
            OriginUrl = "https://events.example.test/feed",
            AdapterType = "rss",
            AccessMethod = "https",
            Owner = "tests"
        };
        db.DataSources.Add(source);
        var completed = CreateRun(Guid.NewGuid(), source.Id, "health-success");
        completed.Status = "completed";
        completed.CompletedAt = completed.StartedAt.AddMinutes(2);
        var failed = CreateRun(Guid.NewGuid(), source.Id, "health-failure");
        failed.Status = "failed";
        failed.ErrorCode = "request_timeout";
        failed.CompletedAt = completed.CompletedAt.Value.AddMinutes(2);
        db.ScrapeRuns.AddRange(completed, failed, CreateRun(Guid.NewGuid(), source.Id, "health-running"));
        await db.SaveChangesAsync();

        var health = await new IngestionAdminQueries(db).ReadHealthAsync(source.Id, CancellationToken.None);

        Assert.Equal(completed.CompletedAt, health.LastSuccessfulRun);
        Assert.Equal(1, health.SuccessfulRuns);
        Assert.Equal(1, health.FailedRuns);
        Assert.Equal(0, health.CancelledRuns);
        Assert.Equal("request_timeout", Assert.Single(health.RecentFailureCodes));
    }

    [Fact]
    public async Task Source_external_identity_is_unique_and_occurrence_timestamps_are_utc()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var atUtc = new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero);
        var occurrence = new EventOccurrence
        {
            Id = Guid.NewGuid(),
            EventId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070304"),
            StartAt = atUtc,
            EndAt = atUtc.AddHours(1),
            Timezone = "Europe/Budapest",
            Location = GeometryFactory.CreatePoint(new Coordinate(16.1, 45.1)),
            CountyId = "fixture-county-01",
            Status = "scheduled"
        };
        context.EventOccurrences.Add(occurrence);
        await context.SaveChangesAsync();

        var roundTrip = await context.EventOccurrences.SingleAsync(item => item.Id == occurrence.Id);
        Assert.Equal(TimeSpan.Zero, roundTrip.StartAt.Offset);

        var poiId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070303");
        var sourceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301");
        context.PoiSources.AddRange(
            CreatePoiSource(poiId, sourceId, "duplicate-key"),
            CreatePoiSource(poiId, sourceId, "duplicate-key"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        Assert.Empty(await context.PoiSources
            .Where(source => source.ExternalId == "duplicate-key")
            .ToListAsync());
    }

    [Fact]
    public async Task Event_quality_review_detects_duplicates_without_auto_merging_and_audits_moderation()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var sourceId = Guid.NewGuid();
        var source = new DataSource
        {
            Id = sourceId,
            Name = "Synthetic quality test source",
            OriginUrl = "https://events.example.test/quality",
            AdapterType = "fixture",
            AccessMethod = "fixture",
            ApprovalStatus = "approved",
            LegalBasis = "Synthetic test data",
            LicenseUrl = "https://example.test/license",
            Attribution = "Synthetic test data attribution",
            RobotsPolicy = "allowed",
            RequestBudget = 0,
            MonthlyCostCap = 0,
            Enabled = false,
            Owner = "tests"
        };
        var moderatorId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var existingEventId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070304");
        var existingSourceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301");
        var existingSource = await context.DataSources.SingleAsync(item => item.Id == existingSourceId);
        existingSource.ApprovalStatus = "approved";
        existingSource.LegalBasis = "Synthetic test data";
        existingSource.LicenseUrl = "https://example.test/existing-license";
        existingSource.Attribution = "Synthetic existing source";
        existingSource.RobotsPolicy = "allowed";
        var run = CreateRun(Guid.NewGuid(), sourceId, $"quality-run-{Guid.NewGuid():N}");
        var normalized = EventNormalizer.Normalize(new ParsedEvent(
            $"quality-external-{Guid.NewGuid():N}",
            "Synthetic event",
            "Duplicate fixture event",
            "https://events.example.test/synthetic",
            "2030-01-11T00:00:00Z",
            "2030-01-11T02:00:00Z",
            "Synthetic fixture venue",
            19.041,
            47.498));
        var staging = EventNormalizer.ToStagingRecord(run.Id, normalized);
        context.DataSources.Add(source);
        context.ScrapeRuns.Add(run);
        context.StagingRecords.Add(staging);
        context.EventSources.Add(new EventSource
        {
            Id = Guid.NewGuid(),
            EventId = existingEventId,
            OccurrenceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070305"),
            SourceId = existingSourceId,
            ExternalId = $"existing-source-{Guid.NewGuid():N}",
            Url = existingSource.OriginUrl,
            ContentHash = "existing-fixture-hash",
            FirstSeen = new DateTimeOffset(2029, 1, 1, 0, 0, 0, TimeSpan.Zero),
            LastSeen = new DateTimeOffset(2029, 1, 1, 0, 0, 0, TimeSpan.Zero),
            Confidence = 1,
            LicenseRef = existingSource.LicenseUrl
        });
        context.Users.Add(new MomapUser
        {
            Id = moderatorId,
            NormalizedEmail = $"{moderatorId:N}@example.test",
            Status = "active",
            CreatedAt = DateTimeOffset.UtcNow
        });
        context.Organizations.Add(new Organization
        {
            Id = organizationId,
            Name = "Synthetic moderator organization",
            Kind = "internal",
            Status = "active",
            CreatedAt = DateTimeOffset.UtcNow
        });
        context.Memberships.Add(new Membership
        {
            UserId = moderatorId,
            OrganizationId = organizationId,
            Role = "moderator",
            Status = "active"
        });
        await context.SaveChangesAsync();

        var quality = new EventQualityService(context);
        await using var competingContext = new MomapDbContext(fixture.Options);
        var queueResults = await Task.WhenAll(
            quality.QueuePendingAsync(CancellationToken.None),
            new EventQualityService(competingContext).QueuePendingAsync(CancellationToken.None));
        Assert.Equal(1, queueResults.Sum());
        var review = await context.ReviewQueue.SingleAsync(item => item.EntityId == staging.Id);
        Assert.Contains(
            review.ReasonCodes.RootElement.EnumerateArray().Select(value => value.GetString()),
            value => value?.StartsWith("possible_duplicate:", StringComparison.Ordinal) == true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => quality.DecideAsync(
            staging.Id,
            moderatorId,
            "approve",
            DateTimeOffset.UtcNow,
            CancellationToken.None));
        Assert.Equal(1, await context.Events.CountAsync(item => item.CanonicalTitle == "Synthetic event"));

        var existingOccurrenceCount = await context.EventOccurrences.CountAsync(
            item => item.EventId == existingEventId);
        var result = await quality.DecideAsync(
            staging.Id,
            moderatorId,
            "merge",
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            existingEventId);
        Assert.Equal(existingEventId, result.EventId);
        Assert.NotNull(result.OccurrenceId);
        Assert.Equal(Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070305"), result.OccurrenceId);
        Assert.Equal(1, await context.Events.CountAsync(item => item.CanonicalTitle == "Synthetic event"));
        Assert.Equal(existingOccurrenceCount, await context.EventOccurrences.CountAsync(
            item => item.EventId == existingEventId));
        Assert.Equal("published", await context.StagingRecords
            .Where(item => item.Id == staging.Id)
            .Select(item => item.Status)
            .SingleAsync());
        Assert.True(await context.EventSources.AnyAsync(item =>
            item.EventId == result.EventId &&
            item.SourceId == sourceId &&
            item.LicenseRef == source.LicenseUrl));
        Assert.Equal(2, await context.EventSources
            .Where(item => item.EventId == existingEventId)
            .Select(item => item.SourceId)
            .Distinct()
            .CountAsync());
        Assert.True(await context.AuditLogs.AnyAsync(item =>
            item.ActorId == moderatorId &&
            item.EntityId == staging.Id &&
            item.Action == "event_staging_merge"));

        var thirdOccurrenceRun = CreateRun(Guid.NewGuid(), sourceId, $"quality-run-{Guid.NewGuid():N}");
        var thirdOccurrenceNormalized = EventNormalizer.Normalize(new ParsedEvent(
            $"quality-external-{Guid.NewGuid():N}",
            "Synthetic event",
            "Later occurrence",
            "https://events.example.test/synthetic",
            "2030-03-20T10:00:00Z",
            "2030-03-20T12:00:00Z",
            "Synthetic fixture venue",
            19.041,
            47.498));
        var thirdOccurrenceStaging = EventNormalizer.ToStagingRecord(
            thirdOccurrenceRun.Id,
            thirdOccurrenceNormalized);
        context.ScrapeRuns.Add(thirdOccurrenceRun);
        context.StagingRecords.Add(thirdOccurrenceStaging);
        await context.SaveChangesAsync();
        Assert.Equal(1, await quality.QueuePendingAsync(CancellationToken.None));

        var thirdOccurrenceResult = await quality.DecideAsync(
            thirdOccurrenceStaging.Id,
            moderatorId,
            "add_occurrence",
            DateTimeOffset.UtcNow,
            CancellationToken.None,
            existingEventId);
        Assert.Equal(existingEventId, thirdOccurrenceResult.EventId);
        Assert.Equal(
            existingOccurrenceCount + 1,
            await context.EventOccurrences.CountAsync(item => item.EventId == existingEventId));

        context.EventSources.RemoveRange(await context.EventSources
            .Where(item => item.EventId == result.EventId &&
                (item.SourceId == sourceId || item.SourceId == existingSourceId))
            .ToListAsync());
        context.EventOccurrences.Remove(await context.EventOccurrences
            .SingleAsync(item => item.Id == thirdOccurrenceResult.OccurrenceId));
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Expiration_is_soft_and_preserves_a_canonical_event_with_an_ongoing_occurrence(bool hasOngoingOccurrence)
    {
        await using var context = new MomapDbContext(fixture.Options);
        var eventId = Guid.NewGuid();
        var occurrenceId = Guid.NewGuid();
        var oldDate = new DateTimeOffset(2020, 1, 1, 10, 0, 0, TimeSpan.Zero);
        context.Events.Add(new MomapEvent
        {
            Id = eventId,
            CanonicalTitle = "Synthetic expired event",
            NormalizedTitle = "synthetic expired event",
            Category = "test",
            CanonicalStatus = "active",
            ModerationStatus = "approved",
            CreatedAt = oldDate,
            UpdatedAt = oldDate
        });
        context.EventOccurrences.Add(new EventOccurrence
        {
            Id = occurrenceId,
            EventId = eventId,
            StartAt = oldDate,
            EndAt = oldDate.AddHours(2),
            Timezone = "UTC",
            Location = GeometryFactory.CreatePoint(new Coordinate(19.05, 47.45)),
            CountyId = "fixture-county-01",
            Status = "scheduled",
            PublishedAt = oldDate
        });
        if (hasOngoingOccurrence)
        {
            context.EventOccurrences.Add(new EventOccurrence
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                StartAt = oldDate.AddHours(12),
                EndAt = oldDate.AddDays(2),
                Timezone = "UTC",
                Location = GeometryFactory.CreatePoint(new Coordinate(19.05, 47.45)),
                CountyId = "fixture-county-01",
                Status = "scheduled",
                PublishedAt = oldDate
            });
        }

        await context.SaveChangesAsync();

        var changed = await new EventQualityService(context).ExpireEventsAsync(
            oldDate.AddDays(1),
            CancellationToken.None);

        Assert.Equal(1, changed);
        var occurrence = await context.EventOccurrences.SingleAsync(item => item.Id == occurrenceId);
        var item = await context.Events.SingleAsync(record => record.Id == eventId);
        Assert.Equal("expired", occurrence.Status);
        Assert.Null(occurrence.PublishedAt);
        Assert.Equal(hasOngoingOccurrence ? "active" : "expired", item.CanonicalStatus);
        if (hasOngoingOccurrence)
        {
            Assert.True(await context.EventOccurrences.AnyAsync(record =>
                record.EventId == eventId && record.Status == "scheduled" && record.PublishedAt != null));

            // Keep the shared fixture isolated from other expiry tests.
            var ongoing = await context.EventOccurrences.SingleAsync(record =>
                record.EventId == eventId && record.Status == "scheduled");
            ongoing.Status = "expired";
            ongoing.PublishedAt = null;
            await context.SaveChangesAsync();
        }
        Assert.True(await context.EventOccurrences.AnyAsync(record => record.Id == occurrenceId));
    }

    [Fact]
    public async Task Stale_source_occurrences_are_withdrawn_without_deleting_history()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var eventId = Guid.NewGuid();
        var occurrenceId = Guid.NewGuid();
        var now = new DateTimeOffset(2040, 1, 1, 0, 0, 0, TimeSpan.Zero);
        context.Events.Add(new MomapEvent
        {
            Id = eventId,
            CanonicalTitle = "Synthetic stale event",
            NormalizedTitle = "synthetic stale event",
            Category = "test",
            CanonicalStatus = "active",
            ModerationStatus = "approved",
            CreatedAt = now.AddDays(-30),
            UpdatedAt = now.AddDays(-30)
        });
        context.EventOccurrences.Add(new EventOccurrence
        {
            Id = occurrenceId,
            EventId = eventId,
            StartAt = now.AddDays(10),
            Timezone = "UTC",
            Location = GeometryFactory.CreatePoint(new Coordinate(19.05, 47.45)),
            CountyId = "fixture-county-01",
            Status = "scheduled",
            PublishedAt = now.AddDays(-30),
            SourceVerifiedAt = now.AddDays(-30)
        });
        await context.SaveChangesAsync();

        var changed = await new EventQualityService(context).MarkStaleOccurrencesAsync(
            now,
            TimeSpan.FromDays(14),
            CancellationToken.None);

        Assert.Equal(1, changed);
        var occurrence = await context.EventOccurrences.SingleAsync(item => item.Id == occurrenceId);
        Assert.Equal("stale", occurrence.Status);
        Assert.Null(occurrence.PublishedAt);
        Assert.True(await context.EventOccurrences.AnyAsync(item => item.Id == occurrenceId));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            new EventQualityService(context).MarkStaleOccurrencesAsync(
                now,
                TimeSpan.Zero,
                CancellationToken.None));
    }

    [Fact]
    public async Task Snapshot_publish_is_atomic_and_verified_rollback_restores_last_good_version()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var sourceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301");
        var poiId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070303");
        var eventId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070304");
        var occurrenceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070305");
        var source = await context.DataSources.SingleAsync(item => item.Id == sourceId);
        source.ApprovalStatus = "approved";
        source.LegalBasis = "Synthetic test data";
        source.LicenseUrl = "https://example.test/license";
        source.Attribution = "Synthetic test data attribution";
        source.RobotsPolicy = "allowed";
        var poiSource = CreatePoiSource(poiId, sourceId, $"snapshot-poi-{Guid.NewGuid():N}");
        poiSource.LicenseRef = source.LicenseUrl!;
        context.PoiSources.Add(poiSource);
        context.EventSources.Add(new EventSource
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            OccurrenceId = occurrenceId,
            SourceId = sourceId,
            ExternalId = $"snapshot-event-{Guid.NewGuid():N}",
            Url = source.OriginUrl,
            ContentHash = "snapshot-hash",
            FirstSeen = new DateTimeOffset(2029, 1, 1, 0, 0, 0, TimeSpan.Zero),
            LastSeen = new DateTimeOffset(2029, 1, 1, 0, 0, 0, TimeSpan.Zero),
            Confidence = 1,
            LicenseRef = source.LicenseUrl
        });
        await context.SaveChangesAsync();

        var storage = new MemorySnapshotManifestStorage();
        var publisher = new SnapshotPublisher(context, storage);
        var firstTime = new DateTimeOffset(2029, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var first = await publisher.PublishAsync(firstTime, CancellationToken.None);
        var second = await publisher.PublishAsync(firstTime.AddDays(1), CancellationToken.None);

        Assert.Equal(2, first.RecordCount);
        Assert.NotEqual(first.Version, second.Version);
        Assert.Equal(1, await context.SnapshotVersions.CountAsync(item => item.State == "published"));
        var firstSnapshot = await context.SnapshotVersions.SingleAsync(item => item.Version == first.Version);
        var manifestContent = await storage.GetAsync(first.ManifestKey, CancellationToken.None)
            ?? throw new InvalidOperationException("Snapshot manifest was not persisted.");
        var manifest = JsonDocument.Parse(manifestContent);
        Assert.Equal(1, manifest.RootElement.GetProperty("pois").GetArrayLength());
        Assert.Equal(1, manifest.RootElement.GetProperty("events").GetArrayLength());
        Assert.Equal(1, manifest.RootElement.GetProperty("events")[0].GetProperty("sources").GetArrayLength());

        Assert.Equal(first.Version, await publisher.RollbackAsync(firstSnapshot.Id, CancellationToken.None));
        Assert.Equal(1, await context.SnapshotVersions.CountAsync(item => item.State == "published"));
        Assert.Equal("published", await context.SnapshotVersions
            .Where(item => item.Version == first.Version)
            .Select(item => item.State)
            .SingleAsync());

        var secondSnapshot = await context.SnapshotVersions.SingleAsync(item => item.Version == second.Version);
        Assert.Equal(second.Version, await publisher.RollbackAsync(secondSnapshot.Id, CancellationToken.None));
        Assert.Equal(first.Version, await publisher.RollbackAsync(firstSnapshot.Id, CancellationToken.None));
        Assert.Equal(1, await context.SnapshotVersions.CountAsync(item => item.State == "published"));

        storage.ThrowOnWrite = true;
        await Assert.ThrowsAsync<IOException>(() => publisher.PublishAsync(
            firstTime.AddDays(2),
            CancellationToken.None));
        Assert.Equal(first.Version, await context.SnapshotVersions
            .Where(item => item.State == "published")
            .Select(item => item.Version)
            .SingleAsync());

        var snapshotIds = await context.SnapshotVersions.Select(item => item.Id).ToListAsync();
        context.SnapshotItems.RemoveRange(await context.SnapshotItems
            .Where(item => snapshotIds.Contains(item.SnapshotId))
            .ToListAsync());
        context.SnapshotVersions.RemoveRange(await context.SnapshotVersions
            .Where(item => snapshotIds.Contains(item.Id))
            .ToListAsync());
        await context.SaveChangesAsync();
    }

    private static PoiSource CreatePoiSource(Guid poiId, Guid sourceId, string externalId)
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return new PoiSource
        {
            Id = Guid.NewGuid(),
            PoiId = poiId,
            SourceId = sourceId,
            ExternalId = externalId,
            FirstSeen = now,
            LastSeen = now,
            ContentHash = "fixture-hash",
            LicenseRef = "Synthetic test fixture only"
        };
    }

    private static ScrapeRun CreateRun(
        Guid id,
        Guid sourceId,
        string idempotencyKey,
        decimal costEstimate = 0) => new()
        {
            Id = id,
            SourceId = sourceId,
            StartedAt = new DateTimeOffset(2026, 8, 1, 10, 0, 0, TimeSpan.Zero),
            Status = "running",
            CorrelationId = Guid.NewGuid().ToString("N"),
            IdempotencyKey = idempotencyKey,
            CostEstimate = costEstimate
        };

    private static StagingRecord CreateStagingRecord(Guid runId, string fingerprint)
    {
        var normalizedEvent = EventNormalizer.Normalize(new ParsedEvent(
            $"fixture-{Guid.NewGuid():N}",
            "Synthetic staging event",
            null,
            "https://events.example.test/staging",
            "2030-01-01T10:00:00Z",
            null,
            "Synthetic staging venue",
            19.05,
            47.45));
        var normalized = normalizedEvent with { Fingerprint = fingerprint };
        return new StagingRecord
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            RecordType = "event",
            NormalizedJson = JsonDocument.Parse(JsonSerializer.Serialize(normalized)),
            Fingerprint = fingerprint,
            QualityScore = normalized.QualityScore,
            Status = "pending",
            ReasonCodes = JsonDocument.Parse("[]")
        };
    }

    private static async Task<bool> SaveRunAsync(MomapDbContext context, ScrapeRun run)
    {
        context.ScrapeRuns.Add(run);
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            return false;
        }
    }

    private static async Task<bool> SaveStagingRecordAsync(MomapDbContext context, StagingRecord record)
    {
        context.StagingRecords.Add(record);
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            context.ChangeTracker.Clear();
            return false;
        }
    }

    private static async Task<T> ScalarAsync<T>(MomapDbContext context, string sql)
    {
        var connection = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            var result = await command.ExecuteScalarAsync();
            if (result is null or DBNull)
            {
                throw new InvalidOperationException("The database scalar query returned no value.");
            }

            return (T)Convert.ChangeType(result, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static async Task<(int Counties, int Settlements, int Pois, int Occurrences, int Sources)> ReadCountsAsync(
        MomapDbContext context) => (
        await context.Counties.CountAsync(),
        await context.Settlements.CountAsync(),
        await context.Pois.CountAsync(),
        await context.EventOccurrences.CountAsync(),
        await context.DataSources.CountAsync());

    private sealed class MemorySnapshotManifestStorage : ISnapshotManifestStorage
    {
        private readonly Dictionary<string, byte[]> _contents = new(StringComparer.Ordinal);

        public bool ThrowOnWrite { get; set; }

        public Task<string> PutAsync(string key, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ThrowOnWrite)
            {
                throw new IOException("Synthetic snapshot storage failure.");
            }

            _contents.Add(key, content.ToArray());
            return Task.FromResult(key);
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_contents.TryGetValue(key, out var content) ? content : null);
        }
    }
}
