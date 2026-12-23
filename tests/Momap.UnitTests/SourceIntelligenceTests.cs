using System.Text;
using System.Text.Json;
using Momap.DataEngine.Ingestion;

namespace Momap.UnitTests;

public sealed class SourceIntelligenceTests
{
    [Fact]
    public async Task Discovery_inbox_persists_only_pending_same_origin_document_evidence()
    {
        var input = Encoding.UTF8.GetBytes("""
            <html><head>
              <link rel="alternate" type="application/rss+xml" href="/events.xml">
              <link rel="alternate" type="text/calendar" href="/events.ics">
              <link rel="alternate" type="application/rss+xml" href="https://other.example.test/a">
              <link rel="alternate" type="text/calendar" href="/feed?tracking=secret">
              <script type="application/ld+json">{"@type":"Event"}</script>
            </head></html>
            """);
        var url = new Uri("https://city.example.test/calendar");
        var folder = Directory.CreateTempSubdirectory("momap-inbox-");
        try
        {
            var first = new SourceCandidateInbox(folder.FullName, TimeProvider.System);
            var second = new SourceCandidateInbox(folder.FullName, TimeProvider.System);
            var results = await Task.WhenAll(new[] { first, second }.Select(inbox =>
                inbox.RecordAsync(input, url, true, CandidateGeography.Debrecen, CandidatePublisher.Municipality, CancellationToken.None)));

            Assert.Equal(3, results.Sum());
            var observedKinds = new List<string>();
            foreach (var file in folder.GetFiles("*.json"))
            {
                using var record = JsonDocument.Parse(await File.ReadAllTextAsync(file.FullName));
                var root = record.RootElement;
                Assert.Equal(LocalRawPayloadStore.Sha256(input), root.GetProperty("documentHash").GetString());
                Assert.Equal("debrecen", root.GetProperty("geography").GetString());
                Assert.Equal("pending", root.GetProperty("candidate").GetProperty("status").GetString());
                foreach (var right in new[] { "access", "extraction", "storage", "republication" })
                {
                    Assert.Equal("pending", root.GetProperty(right).GetProperty("decision").GetString());
                    Assert.Equal(JsonValueKind.Null, root.GetProperty(right).GetProperty("reviewer").ValueKind);
                    Assert.Equal(JsonValueKind.Null, root.GetProperty(right).GetProperty("reviewedAt").ValueKind);
                }

                observedKinds.Add(root.GetProperty("candidate").GetProperty("kind").GetString()!);
            }

            Assert.Equal(new[] { "ics", "jsonld", "rss" }, observedKinds.Order(StringComparer.Ordinal));
            Assert.Empty(folder.GetFiles("*.tmp"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("article", "h2", "Budapest fixture")]
    [InlineData(".agenda-item", ".event-name", "Debrecen fixture")]
    public void Selector_review_proves_exact_publishable_titles_without_approving_a_profile(
        string eventSelector, string titleSelector, string title)
    {
        var markup = Encoding.UTF8.GetBytes($"""
            <article class="agenda-item">
              <h2 class="event-name">{title}</h2><time datetime="2026-08-01T10:00:00+02:00"></time>
              <span class="venue" data-longitude="19.05" data-latitude="47.5">Fixture venue</span>
            </article>
            <aside>Unrelated information</aside>
            """);
        var profile = new MunicipalSourceOptions
        {
            EventSelector = eventSelector,
            TitleSelector = titleSelector,
            StartSelector = "time",
            VenueSelector = ".venue",
            GeographicSelector = ".venue"
        };
        var url = new Uri("https://city.example.test/events");
        var verified = SelectorFixtureReview.Evaluate(markup, url, profile, [title]);
        Assert.True(verified.MatchesFixture);
        Assert.Equal(1, verified.Publishable);
        Assert.Equal(SourceRightStatus.Pending, profile.Rights.Access);
        profile.EventSelector += ", aside";
        Assert.False(SelectorFixtureReview.Evaluate(markup, url, profile, [title]).MatchesFixture);
    }

    [Fact]
    public void Selector_review_bounds_extraction_on_large_fixtures()
    {
        const string item = """
            <article><h2>Fixture</h2><time datetime="2026-08-01T10:00:00+02:00"></time>
            <span class="venue" data-longitude="19.05" data-latitude="47.5">Fixture venue</span></article>
            """;
        var markup = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(item, 600)));
        var profile = new MunicipalSourceOptions
        {
            EventSelector = "article",
            TitleSelector = "h2",
            StartSelector = "time",
            VenueSelector = ".venue",
            GeographicSelector = ".venue"
        };

        var outcome = SelectorFixtureReview.Evaluate(markup, new Uri("https://city.example.test"), profile, ["Fixture"]);
        Assert.False(outcome.MatchesFixture);
        Assert.Equal(2, outcome.Extracted);
    }
}
