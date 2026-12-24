using System.Text.Json;
using Momap.Infrastructure.Persistence.Entities;
using static Momap.DataEngine.Catalog.EditorialEventBatch;

namespace Momap.UnitTests;

public sealed class EditorialEventBatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private static Candidate Row() => new("editorial-test", "Synthetic event", "Budapest", "Synthetic venue",
        "Synthetic address", "2026-12-27T18:00:00+01:00", "Europe/Budapest", null, "concert", "event",
        "https://events.example.test/event", new Coordinates(19.05, 47.49, "https://events.example.test/venue", "venue"),
        "2026-12-24", "review_required", "candidate", false);

    private static byte[] Bytes(params Candidate[] rows) =>
        JsonSerializer.SerializeToUtf8Bytes(new Manifest("momap-editorial-event-candidates-v1", "2026-12-24",
            "Synthetic test", new Dictionary<string, int> { ["Budapest"] = rows.Length }, rows), new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void Candidate_cannot_be_promoted_or_sponsored_in_manifest()
    {
        Assert.Single(ReadManifest(Bytes(Row())).Events);
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row() with { Sponsored = true })));
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row() with { RightsStatus = "approved" })));
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row() with { PublicationStatus = "published" })));
    }

    [Fact]
    public void Candidate_rejects_bad_time_location_and_duplicate()
    {
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row() with { StartTime = "2026-12-27T18:00:00+02:00" })));
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row() with { Coordinates = new Coordinates(0, 0, "https://example.test", "venue") })));
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row(), Row())));
        Assert.Throws<InvalidDataException>(() => ReadManifest(Bytes(Row(), Row() with { ExternalId = "other-id" })));
    }

    [Fact]
    public void Review_requires_exact_hash_fresh_verification_and_future_event()
    {
        var bytes = Bytes(Row());
        var manifest = ReadManifest(bytes);
        var approval = new Approval(Row().ExternalId, Guid.NewGuid(), "https://events.example.test/license",
            "Synthetic permission", Now, true, true);
        var review = new Review(Hash(bytes), [approval]);

        Assert.Single(SelectApproved(manifest, Hash(bytes), review, Now));
        Assert.Throws<InvalidDataException>(() => SelectApproved(manifest, "wrong", review, Now));
        Assert.Throws<InvalidDataException>(() => SelectApproved(manifest, Hash(bytes), review with { Approvals = [approval with { VenueConfirmed = false }] }, Now));
        Assert.Throws<InvalidDataException>(() => SelectApproved(manifest, Hash(bytes), review, Now.AddDays(4)));
    }

    [Fact]
    public void Source_policy_fails_closed_for_wrong_host_or_paid_or_enabled_source()
    {
        var source = new DataSource
        {
            Id = Guid.NewGuid(),
            OriginUrl = "https://events.example.test/",
            AccessMethod = "offline",
            AdapterType = "event-batch",
            ApprovalStatus = "approved",
            ReviewedAt = Now,
            RobotsPolicy = "allowed",
            LegalBasis = "Synthetic permission",
            LicenseUrl = "https://events.example.test/license",
            Attribution = "Synthetic source",
            Owner = "tests"
        };
        var approval = new Approval(Row().ExternalId, source.Id, source.LicenseUrl!,
            "Synthetic permission", Now, true, true);
        Assert.True(IsApprovedOfflineSource(source, Row(), approval));
        Assert.False(IsApprovedOfflineSource(source, Row() with { SourceUrl = "https://other.example.test/event" }, approval));
        source.Enabled = true;
        Assert.False(IsApprovedOfflineSource(source, Row(), approval));
        source.Enabled = false;
        source.MonthlyCostCap = 1;
        Assert.False(IsApprovedOfflineSource(source, Row(), approval));
    }
}
