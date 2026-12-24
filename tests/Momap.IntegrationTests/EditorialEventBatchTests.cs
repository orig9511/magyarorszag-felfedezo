using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Publication;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite.Geometries;
using static Momap.DataEngine.Catalog.EditorialEventBatch;

namespace Momap.IntegrationTests;

[Collection("PostGIS")]
public sealed class EditorialEventBatchTests(PostgisDatabaseFixture fixture)
{
    [Fact]
    public async Task Offline_stage_is_idempotent_and_does_not_publish_or_create_commercial_records()
    {
        await using var db = new MomapDbContext(fixture.Options);
        var now = new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
        var sourceId = Guid.NewGuid();
        var countyId = $"ed-{Guid.NewGuid():N}"[..20];
        var externalId = $"editorial-{Guid.NewGuid():N}";
        var factory = new GeometryFactory(new PrecisionModel(), 4326);
        var polygon = factory.CreatePolygon([
            new Coordinate(19.04, 47.48), new Coordinate(19.06, 47.48),
            new Coordinate(19.06, 47.50), new Coordinate(19.04, 47.50), new Coordinate(19.04, 47.48)]);
        db.Counties.Add(new County
        {
            Id = countyId,
            Name = "Synthetic editorial boundary",
            AdminCode = countyId,
            Geometry = factory.CreateMultiPolygon([polygon]),
            SourceName = "Test",
            LicenseRef = "Synthetic fixture",
            SourceVersion = "1",
            UpdatedAt = now
        });
        var source = new DataSource
        {
            Id = sourceId,
            Name = "Synthetic editorial source",
            OriginUrl = "https://events.example.test/",
            AdapterType = "event-batch",
            AccessMethod = "offline",
            ApprovalStatus = "approved",
            LegalBasis = "Synthetic fixture",
            LicenseUrl = "https://events.example.test/license",
            Attribution = "Test source",
            Owner = "tests",
            RobotsPolicy = "allowed",
            ReviewedAt = now
        };
        db.DataSources.Add(source);
        await db.SaveChangesAsync();

        try
        {
            var row = new Candidate(externalId, externalId, "Budapest", "Synthetic venue", "Synthetic address",
                "2026-12-27T18:00:00+01:00", "Europe/Budapest", null, "concert", "event",
                "https://events.example.test/event", new Momap.DataEngine.Catalog.EditorialEventBatch.Coordinates(19.05, 47.49, "https://events.example.test/venue", "venue"),
                "2026-12-24", "review_required", "candidate", false);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new Manifest("momap-editorial-event-candidates-v1",
                "2026-12-24", "Synthetic fixture", new Dictionary<string, int> { ["Budapest"] = 1 }, [row]),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var approval = new Approval(externalId, sourceId, source.LicenseUrl!, "Synthetic approval", now, true, true);
            var review = new Review(Hash(bytes), [approval]);
            var publisher = new SnapshotPublisher(db, new LocalSnapshotManifestStorage(Path.GetTempPath()));
            var store = new TestStorage();

            var first = await StageAsync(db, store, publisher, bytes, review, now, CancellationToken.None);
            Assert.Equal(1, first.Inserted);
            var repeat = await StageAsync(db, store, publisher, bytes, review, now, CancellationToken.None);
            Assert.Equal(0, repeat.Inserted);
            Assert.Equal(1, repeat.Unchanged);
            Assert.Equal(first.StagingIds, repeat.StagingIds);
            Assert.Equal(1, store.Writes);
            Assert.Equal("pending", (await db.StagingRecords.SingleAsync(item => item.Id == first.StagingIds[0])).Status);
            Assert.False(await db.EventSources.AnyAsync(item => item.SourceId == sourceId));
            Assert.False(await db.PoiSources.AnyAsync(item => item.SourceId == sourceId));

            source.ApprovalStatus = "rejected";
            await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                StageAsync(db, store, publisher, bytes, review, now, CancellationToken.None));
        }
        finally
        {
            db.ChangeTracker.Clear();
            var runs = db.ScrapeRuns.Where(run => run.SourceId == sourceId).Select(run => run.Id);
            await db.StagingRecords.Where(row => runs.Contains(row.RunId)).ExecuteDeleteAsync();
            await db.RawImports.Where(row => row.SourceId == sourceId).ExecuteDeleteAsync();
            await db.ScrapeRuns.Where(row => row.SourceId == sourceId).ExecuteDeleteAsync();
            await db.DataSources.Where(row => row.Id == sourceId).ExecuteDeleteAsync();
            await db.Counties.Where(row => row.Id == countyId).ExecuteDeleteAsync();
        }
    }

    private sealed class TestStorage : IRawPayloadStore
    {
        public int Writes { get; private set; }

        public Task<string> PutAsync(string sha256, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
        {
            Writes++;
            Assert.Equal(Hash(content.ToArray()), sha256);
            return Task.FromResult("test/" + sha256);
        }
    }
}
