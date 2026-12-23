using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Persistence;
using Momap.DataEngine.Publication;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.IntegrationTests;

[Collection("PostGIS")]
public sealed class StagingFixtureTests(PostgisDatabaseFixture fixture)
{
    [Fact]
    public async Task Approved_fixture_reaches_the_public_snapshot_and_can_be_rolled_back()
    {
        await using var db = new MomapDbContext(fixture.Options);
        Assert.False(await db.SnapshotVersions.AnyAsync(item => item.State == "published"));
        var sourceId = Guid.NewGuid();
        var moderatorId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var title = $"Staging fixture {sourceId:N}";
        var snapshots = new List<string>();
        var directory = Directory.CreateTempSubdirectory("momap-staging-fixture-");
        try
        {
            var source = new DataSource
            {
                Id = sourceId,
                Name = "Synthetic staging feed",
                OriginUrl = "fixture://staging.example.test/events",
                AdapterType = "api",
                AccessMethod = "fixture",
                ApprovalStatus = "draft",
                Owner = "Synthetic test",
                RequestBudget = 2,
                MonthlyCostCap = 0
            };
            db.AddRange(source,
                new MomapUser { Id = moderatorId, NormalizedEmail = $"{moderatorId:N}@example.test", CreatedAt = now },
                new Organization { Id = organizationId, Name = "Synthetic staging team", Kind = "internal", CreatedAt = now },
                new Membership { UserId = moderatorId, OrganizationId = organizationId, Role = "moderator" });
            await db.SaveChangesAsync();

            var options = new DataEngineOptions { Enabled = true, FixtureModeEnabled = true, RawPayloadDirectory = directory.FullName };
            var fetcher = new FixtureFetcher(title, now.AddDays(1));
            var pipeline = new IngestionPipeline(new SourcePolicy(options), fetcher, new SourceAdapterRegistry([new ApiJsonAdapter()]),
                new LocalRawPayloadStore(options), new EfIngestionStore(db), NullLogger<IngestionPipeline>.Instance,
                sourceRunGate: new PostgresSourceRunGate(db));
            Assert.Equal("skipped", (await pipeline.RunAsync(source, now, CancellationToken.None)).Status);
            Assert.Equal(0, fetcher.Calls);

            source.Enabled = true;
            source.ApprovalStatus = "approved";
            source.ReviewedAt = now;
            source.LegalBasis = "Synthetic fixture only";
            source.LicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
            source.Attribution = "MOMAP synthetic staging fixture";
            source.RobotsPolicy = "allowed";
            await db.SaveChangesAsync();

            Assert.Equal(1, (await pipeline.RunAsync(source, now, CancellationToken.None)).Accepted);
            Assert.Equal("duplicate", (await pipeline.RunAsync(source, now, CancellationToken.None)).Status);
            Assert.Equal(1, fetcher.Calls);
            var run = await db.ScrapeRuns.SingleAsync(item => item.SourceId == sourceId);
            Assert.Equal(0, run.CostEstimate);
            var staging = await db.StagingRecords.SingleAsync(item => item.RunId == run.Id);
            Assert.Equal("pending", staging.Status);

            var publisher = new SnapshotPublisher(db, new LocalSnapshotManifestStorage(directory.FullName));
            var previous = await publisher.PublishAsync(now, CancellationToken.None);
            snapshots.Add(previous.Version);
            var review = new EventQualityService(db);
            await review.QueuePendingAsync(CancellationToken.None);
            var decision = await review.DecideAsync(staging.Id, moderatorId, "approve_as_new", now, CancellationToken.None);
            var active = await publisher.PublishAsync(now, CancellationToken.None);
            snapshots.Add(active.Version);

            using var factory = new PostgisApiFactory(fixture.ConnectionString);
            using var client = factory.CreateClient();
            var eventPath = $"/api/v1/events/{decision.EventId}";
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(eventPath)).StatusCode);
            using var viewport = JsonDocument.Parse(await client.GetStringAsync(
                "/api/v1/events/viewport?minLat=47.4&maxLat=47.6&minLng=19&maxLng=19.2"));
            Assert.Equal(active.Version, viewport.RootElement.GetProperty("snapshotVersion").GetString());
            Assert.Contains(viewport.RootElement.GetProperty("items").EnumerateArray(),
                item => item.GetProperty("title").GetString() == title);

            var previousId = await db.SnapshotVersions.Where(item => item.Version == previous.Version).Select(item => item.Id).SingleAsync();
            Assert.Equal(previous.Version, await publisher.RollbackAsync(previousId, CancellationToken.None));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(eventPath)).StatusCode);
        }
        finally
        {
            db.ChangeTracker.Clear();
            var versions = db.SnapshotVersions.Where(item => snapshots.Contains(item.Version));
            await db.SnapshotItems.Where(item => versions.Any(version => version.Id == item.SnapshotId)).ExecuteDeleteAsync();
            await versions.ExecuteDeleteAsync();
            var events = await db.EventSources.Where(item => item.SourceId == sourceId).Select(item => item.EventId).ToArrayAsync();
            var runs = db.ScrapeRuns.Where(item => item.SourceId == sourceId);
            var staged = db.StagingRecords.Where(item => runs.Any(run => run.Id == item.RunId));
            await db.ReviewQueue.Where(item => staged.Any(record => record.Id == item.EntityId)).ExecuteDeleteAsync();
            await db.AuditLogs.Where(item => item.ActorId == moderatorId).ExecuteDeleteAsync();
            await staged.ExecuteDeleteAsync();
            await db.RawImports.Where(item => item.SourceId == sourceId).ExecuteDeleteAsync();
            await runs.ExecuteDeleteAsync();
            await db.EventSources.Where(item => item.SourceId == sourceId).ExecuteDeleteAsync();
            await db.EventOccurrences.Where(item => events.Contains(item.EventId)).ExecuteDeleteAsync();
            await db.Events.Where(item => events.Contains(item.Id)).ExecuteDeleteAsync();
            await db.Memberships.Where(item => item.OrganizationId == organizationId).ExecuteDeleteAsync();
            await db.Organizations.Where(item => item.Id == organizationId).ExecuteDeleteAsync();
            await db.Users.Where(item => item.Id == moderatorId).ExecuteDeleteAsync();
            await db.DataSources.Where(item => item.Id == sourceId).ExecuteDeleteAsync();
            directory.Delete(recursive: true);
        }
    }

    private sealed class FixtureFetcher(string title, DateTimeOffset startsAt) : ISourcePayloadFetcher
    {
        public int Calls { get; private set; }

        public Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            var content = JsonSerializer.SerializeToUtf8Bytes(new[]
            {
                new
                {
                    id = "release-fixture",
                    name = title,
                    startDate = startsAt.ToString("O"),
                    endDate = startsAt.AddHours(2).ToString("O"),
                    url = "https://staging.example.test/events",
                    location = new { name = "Synthetic venue", geo = new { longitude = 19.05, latitude = 47.50 } }
                }
            });
            return Task.FromResult(new SourcePayload(content, "application/json", new Uri(source.OriginUrl), 1));
        }
    }
}
