using Microsoft.EntityFrameworkCore;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Momap.IntegrationTests;

internal static class SyntheticFixtureSeeder
{
    private static readonly Guid SourceId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070301");
    private static readonly Guid SettlementId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070302");
    private static readonly Guid PoiId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070303");
    private static readonly Guid EventId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070304");
    private static readonly Guid OccurrenceOneId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070305");
    private static readonly Guid OccurrenceTwoId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070306");
    private static readonly Guid DebrecenSettlementId =
        Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070307");
    private static readonly Guid DebrecenPoiId =
        Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070308");
    private static readonly DateTimeOffset FixtureTimestamp =
        new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly GeometryFactory GeometryFactory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public static async Task SeedAsync(MomapDbContext context)
    {
        if (!await context.DataSources.AnyAsync(source => source.Id == SourceId))
        {
            context.DataSources.Add(new DataSource
            {
                Id = SourceId,
                Name = "Synthetic integration fixture",
                OriginUrl = "https://example.invalid/momap-test-fixture",
                AdapterType = "fixture",
                AccessMethod = "local",
                ApprovalStatus = "draft",
                LegalBasis = "Synthetic data for automated tests only",
                Attribution = "Synthetic Momap integration fixture; not official geographic data",
                RequestBudget = 0,
                MonthlyCostCap = 0,
                Enabled = false,
                Owner = "tests"
            });
        }

        if (!await context.Counties.AnyAsync(county => county.Id == "fixture-county-01"))
        {
            context.Counties.AddRange(Enumerable.Range(1, 20).Select(CreateSyntheticCounty));
        }

        if (!await context.Settlements.AnyAsync(settlement => settlement.Id == SettlementId))
        {
            context.Settlements.Add(new Settlement
            {
                Id = SettlementId,
                CountyId = "fixture-county-01",
                Name = "Synthetic Budapest test settlement",
                NormalizedName = "synthetic budapest test settlement",
                Centroid = GeometryFactory.CreatePoint(new Coordinate(19.0402, 47.4979)),
                Code = "TEST-SETTLEMENT-BUDAPEST"
            });
        }

        if (!await context.Settlements.AnyAsync(settlement => settlement.Id == DebrecenSettlementId))
        {
            context.Settlements.Add(new Settlement
            {
                Id = DebrecenSettlementId,
                CountyId = "fixture-county-02",
                Name = "Synthetic Debrecen test settlement",
                NormalizedName = "synthetic debrecen test settlement",
                Centroid = GeometryFactory.CreatePoint(new Coordinate(21.6273, 47.5316)),
                Code = "TEST-SETTLEMENT-DEBRECEN"
            });
        }

        if (!await context.Pois.AnyAsync(poi => poi.Id == PoiId))
        {
            context.Pois.Add(new Poi
            {
                Id = PoiId,
                CountyId = "fixture-county-01",
                SettlementId = SettlementId,
                Name = "Synthetic Budapest test POI",
                NormalizedName = "synthetic budapest test poi",
                Category = "attraction",
                Location = GeometryFactory.CreatePoint(new Coordinate(19.041, 47.498)),
                SourceQuality = 1,
                LifecycleStatus = "published",
                PublishedAt = FixtureTimestamp,
                CreatedAt = FixtureTimestamp,
                UpdatedAt = FixtureTimestamp
            });
        }

        if (!await context.Pois.AnyAsync(poi => poi.Id == DebrecenPoiId))
        {
            context.Pois.Add(new Poi
            {
                Id = DebrecenPoiId,
                CountyId = "fixture-county-02",
                SettlementId = DebrecenSettlementId,
                Name = "Synthetic Debrecen test POI",
                NormalizedName = "synthetic debrecen test poi",
                Category = "attraction",
                Location = GeometryFactory.CreatePoint(new Coordinate(21.628, 47.532)),
                SourceQuality = 1,
                LifecycleStatus = "published",
                PublishedAt = FixtureTimestamp,
                CreatedAt = FixtureTimestamp,
                UpdatedAt = FixtureTimestamp
            });
        }

        if (!await context.Events.AnyAsync(item => item.Id == EventId))
        {
            context.Events.Add(new MomapEvent
            {
                Id = EventId,
                CanonicalTitle = "Synthetic event",
                NormalizedTitle = "synthetic event",
                Category = "test",
                CanonicalStatus = "active",
                ModerationStatus = "approved",
                CreatedAt = FixtureTimestamp,
                UpdatedAt = FixtureTimestamp
            });
        }

        await context.SaveChangesAsync();

        if (!await context.EventOccurrences.AnyAsync(item => item.Id == OccurrenceOneId))
        {
            context.EventOccurrences.AddRange(
                CreateOccurrence(OccurrenceOneId, FixtureTimestamp.AddDays(10)),
                CreateOccurrence(OccurrenceTwoId, FixtureTimestamp.AddDays(20)));
            await context.SaveChangesAsync();
        }
    }

    private static County CreateSyntheticCounty(int number)
    {
        var (minX, minY) = number switch
        {
            1 => (19.0, 47.4),
            2 => (21.5, 47.4),
            _ => (16.0 + ((number - 3) % 5) * 0.5, 45.0 + ((number - 3) / 5) * 0.5)
        };
        var polygon = GeometryFactory.CreatePolygon(new[]
        {
            new Coordinate(minX, minY),
            new Coordinate(minX + 0.2, minY),
            new Coordinate(minX + 0.2, minY + 0.2),
            new Coordinate(minX, minY + 0.2),
            new Coordinate(minX, minY)
        });

        return new County
        {
            Id = $"fixture-county-{number:00}",
            Name = $"Synthetic test area {number:00}",
            AdminCode = $"TEST-{number:00}",
            Geometry = GeometryFactory.CreateMultiPolygon([polygon]),
            SourceName = "Momap automated integration fixture",
            LicenseRef = "Synthetic test data; not a licensed or official boundary dataset",
            SourceVersion = "1"
        };
    }

    private static EventOccurrence CreateOccurrence(Guid id, DateTimeOffset startAt) => new()
    {
        Id = id,
        EventId = EventId,
        StartAt = startAt,
        EndAt = startAt.AddHours(2),
        Timezone = "UTC",
        Location = GeometryFactory.CreatePoint(id == OccurrenceOneId
            ? new Coordinate(19.041, 47.498)
            : new Coordinate(21.628, 47.532)),
        CountyId = id == OccurrenceOneId ? "fixture-county-01" : "fixture-county-02",
        SettlementId = id == OccurrenceOneId ? SettlementId : DebrecenSettlementId,
        Status = "scheduled",
        PublishedAt = FixtureTimestamp
    };
}
