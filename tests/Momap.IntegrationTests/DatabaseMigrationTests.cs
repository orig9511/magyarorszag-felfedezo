using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Persistence;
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
    public async Task Migration_and_seed_are_repeatable_without_changing_fixture_counts()
    {
        await using var context = new MomapDbContext(fixture.Options);
        var countsBefore = await ReadCountsAsync(context);
        await context.Database.MigrateAsync();
        await SyntheticFixtureSeeder.SeedAsync(context);
        var countsAfter = await ReadCountsAsync(context);

        var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
        Assert.Equal(3, appliedMigrations.Count());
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
        var firstRun = CreateRun(Guid.NewGuid(), sourceId, "stage-race-one");
        var secondRun = CreateRun(Guid.NewGuid(), sourceId, "stage-race-two");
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

    private static StagingRecord CreateStagingRecord(Guid runId, string fingerprint) => new()
    {
        Id = Guid.NewGuid(),
        RunId = runId,
        RecordType = "event",
        NormalizedJson = JsonDocument.Parse("{}"),
        Fingerprint = fingerprint,
        QualityScore = 1,
        Status = "pending",
        ReasonCodes = JsonDocument.Parse("[]")
    };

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
}
