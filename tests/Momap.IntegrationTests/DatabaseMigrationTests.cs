using Microsoft.EntityFrameworkCore;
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
        Assert.Equal(2, appliedMigrations.Count());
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
        var source = await context.DataSources.SingleAsync();
        source.Enabled = true;

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        Assert.False(await context.DataSources.Where(item => item.Id == source.Id)
            .Select(item => item.Enabled)
            .SingleAsync());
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
