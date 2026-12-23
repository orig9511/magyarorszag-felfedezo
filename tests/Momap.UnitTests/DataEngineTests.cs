using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Momap.DataEngine.Ingestion;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.UnitTests;

public sealed class DataEngineTests
{
    private static readonly Uri FixtureUri = new("fixture://events.example/feed");

    [Fact]
    public void Source_policy_defaults_to_disabled_and_paid_adapters_are_not_supported()
    {
        var source = CreateSource(accessMethod: "https");
        var policy = new SourcePolicy(new DataEngineOptions());

        Assert.False(policy.Evaluate(source).Allowed);
        Assert.Equal("engine_disabled", policy.Evaluate(source).Code);
        source.AdapterType = "firecrawl";
        var enabledPolicy = new SourcePolicy(NetworkOptions());
        Assert.Equal("adapter_disabled_or_unsupported", enabledPolicy.Evaluate(source).Code);

        var unverifiedRobots = CreateSource(accessMethod: "https");
        unverifiedRobots.RobotsPolicy = "not-checked";
        Assert.Equal("robots_policy_not_approved", enabledPolicy.Evaluate(unverifiedRobots).Code);
    }

    [Fact]
    public void Api_adapter_parses_thirty_fixture_events()
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            Enumerable.Range(1, 30).Select(index => EventJson($"fixture-{index}", $"Event {index}")));

        var events = new ApiJsonAdapter().Parse(payload, FixtureUri);

        Assert.Equal(30, events.Count);
        Assert.Equal("Event 30", events[^1].Title);
    }

    [Fact]
    public void Html_adapter_only_extracts_json_ld_event_data()
    {
        var html = """
            <html><script type="application/ld+json">{"@type":"Event","name":"HTML Event","startDate":"2026-08-01T10:00:00Z","location":{"name":"Venue","geo":{"latitude":47.5,"longitude":19.04}}}</script></html>
            """;

        var events = new HtmlJsonLdAdapter().Parse(Encoding.UTF8.GetBytes(html), FixtureUri);

        Assert.Single(events);
        Assert.Equal("HTML Event", events[0].Title);
    }

    [Fact]
    public void Rss_adapter_preserves_georss_coordinates_and_atom_event_url()
    {
        var document = Encoding.UTF8.GetBytes("""
            <feed xmlns="http://www.w3.org/2005/Atom" xmlns:georss="http://www.georss.org/georss">
                <entry><title>Social walk</title><link rel="self" href="/feed/1"/>
                  <link rel="alternate" href="/events/1"/>
                  <georss:point>47.5 19.04</georss:point></entry>
                <entry><title>Missing source URL</title></entry>
            </feed>
            """);
        var parsed = new RssAdapter().Parse(document, new Uri("https://city.example.test/feed"));

        Assert.Equal("https://city.example.test/events/1", parsed[0].Url);
        Assert.Equal(47.5, parsed[0].Latitude);
        Assert.Equal(19.04, parsed[0].Longitude);
        Assert.Null(parsed[1].Url);
    }

    [Fact]
    public void Rss_adapter_rejects_doctype_and_external_entity_payloads()
    {
        var payload = """
            <!DOCTYPE rss [<!ENTITY x SYSTEM "file:///etc/passwd">]>
            <rss><channel><item><title>&x;</title></item></channel></rss>
            """;

        Assert.Throws<System.Xml.XmlException>(() =>
            new RssAdapter().Parse(Encoding.UTF8.GetBytes(payload), FixtureUri));
    }

    [Fact]
    public void Ics_adapter_quarantines_unknown_and_invalid_time_zones()
    {
        var payload = """
            BEGIN:VCALENDAR
            BEGIN:VEVENT
            UID:unknown-zone
            SUMMARY:Unknown timezone
            DTSTART;TZID=Invalid/Zone:20260329T023000
            LOCATION:Venue
            GEO:47.5;19.04
            END:VEVENT
            BEGIN:VEVENT
            UID:dst-gap
            SUMMARY:Invalid local time
            DTSTART;TZID=Europe/Budapest:20260329T023000
            LOCATION:Venue
            GEO:47.5;19.04
            END:VEVENT
            END:VCALENDAR
            """;

        var events = new IcsAdapter().Parse(Encoding.UTF8.GetBytes(payload), FixtureUri);

        Assert.Equal(2, events.Count);
        Assert.Contains("invalid_time_zone", events[0].ParseErrors!);
        Assert.Contains("invalid_local_time", events[1].ParseErrors!);
        Assert.All(events, item => Assert.Null(item.StartsAt));
    }

    [Fact]
    public void Ics_adapter_resolves_ambiguous_daylight_saving_time_deterministically()
    {
        var payload = """
            BEGIN:VCALENDAR
            BEGIN:VEVENT
            UID:dst-fall-back
            SUMMARY:Ambiguous local time
            DTSTART;TZID=Europe/Budapest:20261025T023000
            LOCATION:Venue
            GEO:47.5;19.04
            END:VEVENT
            END:VCALENDAR
            """;

        var parsed = Assert.Single(new IcsAdapter().Parse(Encoding.UTF8.GetBytes(payload), FixtureUri));
        var normalized = EventNormalizer.Normalize(parsed);

        Assert.Empty(normalized.ReasonCodes);
        Assert.Equal(TimeSpan.FromHours(1), normalized.StartsAt!.Value.Offset);
    }

    [Fact]
    public void Ics_weekly_occurrences_preserve_budapest_wall_time_across_daylight_saving()
    {
        var calendar = Encoding.UTF8.GetBytes("""
            BEGIN:VCALENDAR
            BEGIN:VEVENT
            UID:morning-walk
            SUMMARY:Morning walk
            DTSTART;TZID=Europe/Budapest:20260328T100000
            DTEND;TZID=Europe/Budapest:20260328T110000
            RRULE:FREQ=WEEKLY;COUNT=3
            LOCATION:Fixture venue
            GEO:47.5;19.04
            END:VEVENT
            END:VCALENDAR
            """);

        var parsed = new IcsAdapter().Parse(calendar, FixtureUri);

        Assert.Equal(3, parsed.Count);
        Assert.Equal("morning-walk", parsed[0].ExternalId);
        Assert.StartsWith("ics-instance:", parsed[1].ExternalId);
        Assert.Equal(3, parsed.Select(item => item.ExternalId).Distinct().Count());
        Assert.Equal("2026-03-28T10:00:00.0000000+01:00", parsed[0].StartsAt);
        Assert.Equal("2026-04-04T10:00:00.0000000+02:00", parsed[1].StartsAt);
        Assert.Equal("2026-04-11T11:00:00.0000000+02:00", parsed[2].EndsAt);
        Assert.All(parsed, item => Assert.Empty(EventNormalizer.Normalize(item).ReasonCodes));
    }

    [Theory]
    [InlineData("STATUS:CANCELLED", "source_cancellation_requires_review")]
    [InlineData("RRULE:FREQ=DAILY", "unsupported_calendar_occurrence_rule")]
    [InlineData("RECURRENCE-ID:20260503T100000Z", "unsupported_calendar_occurrence_rule")]
    public void Ics_calendar_changes_requiring_review_are_quarantined(string rule, string reason)
    {
        var input = Encoding.UTF8.GetBytes($"""
            BEGIN:VCALENDAR
            BEGIN:VEVENT
            UID:fixture
            SUMMARY:Fixture event
            DTSTART:20260503T100000Z
            LOCATION:Fixture venue
            GEO:47.5;19.04
            {rule}
            END:VEVENT
            END:VCALENDAR
            """);

        var candidate = Assert.Single(new IcsAdapter().Parse(input, FixtureUri));
        Assert.Contains(reason, EventNormalizer.Normalize(candidate).ReasonCodes);
    }

    [Theory]
    [InlineData("https://schema.org/EventCancelled", "source_cancellation_requires_review")]
    [InlineData("https://schema.org/EventRescheduled", "source_schedule_change_requires_review")]
    public void Structured_schedule_changes_preserve_evidence_for_review(string status, string reason)
    {
        var document = Encoding.UTF8.GetBytes($$"""
            { "name": "Fixture", "startDate": "2026-08-01T10:00:00+02:00", "eventStatus": "{{status}}",
              "url": "https://user:secret@example.test/event",
              "location": { "name": "Fixture venue", "geo": { "latitude": 47.5, "longitude": 19.04 } } }
            """);

        var candidate = Assert.Single(new JsonLdAdapter().Parse(document, FixtureUri));
        var normalized = EventNormalizer.Normalize(candidate);

        Assert.Contains(reason, normalized.ReasonCodes);
        Assert.Contains("invalid_event_url", normalized.ReasonCodes);
        Assert.Null(normalized.Url);
    }

    [Fact]
    public void Normalizer_quarantines_missing_location_bad_time_and_large_title()
    {
        var normalized = EventNormalizer.Normalize(new ParsedEvent(
            null,
            new string('x', 301),
            null,
            null,
            "2026-08-01T10:00:00",
            null,
            null,
            190,
            100,
            null));

        Assert.Contains("invalid_title", normalized.ReasonCodes);
        Assert.Contains("invalid_or_missing_start_time", normalized.ReasonCodes);
        Assert.Contains("missing_or_invalid_location", normalized.ReasonCodes);
        Assert.Contains("missing_venue", normalized.ReasonCodes);
        Assert.Equal("quarantined", EventNormalizer.ToStagingRecord(Guid.NewGuid(), normalized).Status);
    }

    [Fact]
    public void Fingerprints_distinguish_same_title_and_time_at_different_venues()
    {
        var first = EventNormalizer.Normalize(new ParsedEvent(
            null, "Concert", null, null, "2026-08-01T10:00:00Z", null, "Hall A", 19.04, 47.5));
        var second = EventNormalizer.Normalize(new ParsedEvent(
            null, "Concert", null, null, "2026-08-01T10:00:00Z", null, "Hall B", 19.05, 47.5));

        Assert.NotEqual(first.Fingerprint, second.Fingerprint);
    }

    [Fact]
    public async Task Disabled_source_performs_zero_fetches()
    {
        var options = FixtureOptions();
        var fetcher = new CountingFetcher(JsonPayload(EventJson("one", "Event")));
        var pipeline = CreatePipeline(options, new MemoryIngestionStore(), fetcher);

        var result = await pipeline.RunAsync(CreateSource(enabled: false), DateTimeOffset.UtcNow, CancellationToken.None);

        Assert.Equal("skipped", result.Status);
        Assert.Equal(0, fetcher.Calls);
    }

    [Fact]
    public async Task Failure_logs_do_not_include_source_query_secrets()
    {
        var source = CreateSource();
        source.OriginUrl = "fixture://events.example.test/feed?token=fixture-token-not-a-secret";
        var logger = new CapturingLogger<IngestionPipeline>();
        var pipeline = new IngestionPipeline(
            new SourcePolicy(FixtureOptions()),
            new FailingFetcher(),
            new SourceAdapterRegistry([new ApiJsonAdapter()]),
            new MemoryPayloadStore(),
            new MemoryIngestionStore(),
            logger);

        await pipeline.RunAsync(source, DateTimeOffset.UtcNow, CancellationToken.None);

        Assert.NotEmpty(logger.Messages);
        Assert.DoesNotContain(logger.Messages, message => message.Contains("fixture-token-not-a-secret"));
    }

    [Fact]
    public async Task Pipeline_is_idempotent_and_deduplicates_across_sources()
    {
        var options = FixtureOptions();
        var store = new MemoryIngestionStore();
        var payload = JsonPayload(EventJson("one", "Same event"));
        var fetcher = new CountingFetcher(payload);
        var pipeline = CreatePipeline(options, store, fetcher);
        var scheduledAt = new DateTimeOffset(2026, 8, 1, 10, 0, 0, TimeSpan.Zero);
        var source = CreateSource();

        var first = await pipeline.RunAsync(source, scheduledAt, CancellationToken.None);
        var sameWindow = await pipeline.RunAsync(
            source,
            scheduledAt.AddMinutes(15),
            CancellationToken.None);
        var anotherSource = await pipeline.RunAsync(
            CreateSource(Guid.NewGuid()),
            scheduledAt,
            CancellationToken.None);

        Assert.Equal(1, first.Accepted);
        Assert.Equal("duplicate", sameWindow.Status);
        Assert.Equal(1, anotherSource.Deduped);
        Assert.Equal(2, fetcher.Calls);
        Assert.Single(store.StagingRecords);
    }

    [Fact]
    public async Task Same_host_fetches_are_serialized()
    {
        var options = FixtureOptions();
        var fetcher = new ConcurrencyFetcher(JsonPayload(EventJson("one", "Event")));
        var pipeline = CreatePipeline(options, new MemoryIngestionStore(), fetcher);

        await Task.WhenAll(
            pipeline.RunAsync(CreateSource(Guid.NewGuid()), DateTimeOffset.UtcNow, CancellationToken.None),
            pipeline.RunAsync(CreateSource(Guid.NewGuid()), DateTimeOffset.UtcNow, CancellationToken.None));

        Assert.Equal(1, fetcher.MaximumActive);
    }

    [Fact]
    public async Task Pipeline_records_cancellation_and_propagates_shutdown()
    {
        var store = new MemoryIngestionStore();
        var pipeline = CreatePipeline(
            FixtureOptions(),
            store,
            new CountingFetcher(JsonPayload(EventJson("one", "Event"))));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            pipeline.RunAsync(CreateSource(), DateTimeOffset.UtcNow, cancellation.Token));

        Assert.Equal("cancelled", Assert.Single(store.CompletedRuns).Status);
    }

    [Fact]
    public async Task Safe_fetcher_retries_429_and_honors_retry_after()
    {
        var options = NetworkOptions();
        var responses = new Queue<HttpResponseMessage>(
        [
            new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero) }
            },
            JsonResponse("[]")
        ]);
        var handler = new QueueHttpHandler(responses);
        var fetcher = new SafeSourcePayloadFetcher(
            new HttpClient(handler),
            options,
            NullLogger<SafeSourcePayloadFetcher>.Instance);

        var result = await fetcher.FetchAsync(CreateSource(accessMethod: "https"), CancellationToken.None);

        Assert.Equal(2, handler.RequestCount);
        Assert.Equal(2, result.RequestCount);
    }

    [Fact]
    public async Task Safe_fetcher_reuses_validated_content_after_not_modified()
    {
        var response = JsonResponse("[]");
        response.Headers.ETag = new EntityTagHeaderValue("\"fixture-v1\"");
        var lastModified = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        response.Content.Headers.LastModified = lastModified;
        var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
            [response, new HttpResponseMessage(HttpStatusCode.NotModified)]));
        using var client = new HttpClient(handler);
        var fetcher = new SafeSourcePayloadFetcher(client, NetworkOptions(), NullLogger<SafeSourcePayloadFetcher>.Instance);
        var source = CreateSource(accessMethod: "https");

        var first = await fetcher.FetchAsync(source, CancellationToken.None);
        first.Content[0] = 0;
        var unchanged = await fetcher.FetchAsync(source, CancellationToken.None);

        Assert.Equal("\"fixture-v1\"", handler.LastIfNoneMatch);
        Assert.Equal<DateTimeOffset?>(lastModified, handler.LastIfModifiedSince);
        Assert.Equal("[]", Encoding.UTF8.GetString(unchanged.Content));
        Assert.Equal(1, unchanged.RequestCount);
    }

    [Fact]
    public async Task Safe_fetcher_revalidates_across_instances_and_detects_changed_content()
    {
        var directory = Directory.CreateTempSubdirectory("momap-conditional-");
        try
        {
            var options = NetworkOptions();
            options.ConditionalCacheDirectory = directory.FullName;
            var source = CreateSource(accessMethod: "https");
            var first = JsonResponse("[]");
            first.Headers.ETag = new EntityTagHeaderValue("\"one\"");
            var lastModified = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
            first.Content.Headers.LastModified = lastModified;

            using var initialClient = new HttpClient(new QueueHttpHandler(new Queue<HttpResponseMessage>([first])));
            var initial = new SafeSourcePayloadFetcher(initialClient, options, NullLogger<SafeSourcePayloadFetcher>.Instance);
            Assert.False((await initial.FetchAsync(source, CancellationToken.None)).RepresentationUnchanged);

            var changed = JsonResponse("[1]");
            changed.Headers.ETag = new EntityTagHeaderValue("\"two\"");
            using var nextHandler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
                [new HttpResponseMessage(HttpStatusCode.NotModified), changed, new HttpResponseMessage(HttpStatusCode.NotModified)]));
            using var nextClient = new HttpClient(nextHandler);
            var next = new SafeSourcePayloadFetcher(nextClient, options, NullLogger<SafeSourcePayloadFetcher>.Instance);
            var cached = await next.FetchAsync(source, CancellationToken.None);
            Assert.Equal("\"one\"", nextHandler.LastIfNoneMatch);
            Assert.Equal<DateTimeOffset?>(lastModified, nextHandler.LastIfModifiedSince);
            Assert.True(cached.RepresentationUnchanged);
            Assert.Equal("[]", Encoding.UTF8.GetString(cached.Content));
            Assert.False((await next.FetchAsync(source, CancellationToken.None)).RepresentationUnchanged);
            Assert.True((await next.FetchAsync(source, CancellationToken.None)).RepresentationUnchanged);
            Assert.Equal("\"two\"", nextHandler.LastIfNoneMatch);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Request_budget_caps_retries_before_the_next_request_is_sent()
    {
        using var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
        [
            new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero) }
            }
        ]));
        using var http = new HttpClient(handler);
        var source = CreateSource(accessMethod: "https");
        source.RequestBudget = 1;
        var fetcher = new SafeSourcePayloadFetcher(http, NetworkOptions(), NullLogger<SafeSourcePayloadFetcher>.Instance);

        var thrown = await Assert.ThrowsAsync<SourceFetchException>(() => fetcher.FetchAsync(source, CancellationToken.None));
        Assert.Equal("source_request_limit", thrown.Code);
        Assert.Equal(1, thrown.Attempts);
        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Safe_fetcher_rejects_not_modified_without_a_matching_cached_response(bool noStore)
    {
        var response = JsonResponse("[]");
        response.Headers.ETag = new EntityTagHeaderValue("\"fixture-v1\"");
        response.Headers.CacheControl = new CacheControlHeaderValue { NoStore = noStore };
        var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
            [response, new HttpResponseMessage(HttpStatusCode.NotModified)]));
        using var client = new HttpClient(handler);
        var fetcher = new SafeSourcePayloadFetcher(client, NetworkOptions(), NullLogger<SafeSourcePayloadFetcher>.Instance);
        var source = CreateSource(accessMethod: "https");

        await fetcher.FetchAsync(source, CancellationToken.None);
        if (!noStore)
        {
            source.Id = Guid.NewGuid();
        }

        var error = await Assert.ThrowsAsync<SourceFetchException>(
            () => fetcher.FetchAsync(source, CancellationToken.None));

        Assert.Equal("unexpected_not_modified", error.Code);
        Assert.Null(handler.LastIfNoneMatch);
    }

    [Fact]
    public async Task Municipal_acquisition_follows_bounded_pagination_and_sitemap()
    {
        var source = CreateSource(accessMethod: "https");
        source.AdapterType = "html";
        source.OriginUrl = "https://events.example.test/events";
        var options = NetworkOptions();
        options.MunicipalSources[source.Id.ToString("D")] = new MunicipalSourceOptions
        {
            Rights = new SourceRights
            {
                Access = SourceRightStatus.Approved,
                Extraction = SourceRightStatus.Approved,
                Storage = SourceRightStatus.Approved,
                Republication = SourceRightStatus.Approved
            },
            AllowedPathPrefix = "/events",
            SitemapPath = "/sitemap.xml",
            EventSelector = "article.event",
            TitleSelector = "h2",
            StartSelector = "time",
            VenueSelector = ".venue",
            GeographicSelector = ".venue",
            NextPageSelector = "a.next",
            BudapestLocalTime = true,
            MaximumDocuments = 4,
            ScheduleIntervalMinutes = 180,
            MinimumRequestIntervalMilliseconds = 100
        };
        var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
        [
            DocumentResponse(MunicipalEvent("One") + """<a class="next" href="/events/page2">More</a>""", "text/html"),
            DocumentResponse("""
                <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                  <url><loc>https://unapproved.example.test/events</loc></url>
                  <url><loc>https://events.example.test/private</loc></url>
                  <url><loc>https://events.example.test/events/sitemap-event</loc></url>
                </urlset>
                """, "application/xml"),
            DocumentResponse(MunicipalEvent("Two") + """<a class="next" href="/events">Loop</a>""", "text/html"),
            DocumentResponse(MunicipalEvent("Three"), "text/html")
        ]));
        using var client = new HttpClient(handler);
        var fetcher = new SafeSourcePayloadFetcher(client, options, NullLogger<SafeSourcePayloadFetcher>.Instance);
        var pipeline = new IngestionPipeline(
            new SourcePolicy(options), fetcher, new SourceAdapterRegistry([new HtmlJsonLdAdapter()]),
            new MemoryPayloadStore(), new MemoryIngestionStore(), NullLogger<IngestionPipeline>.Instance,
            new MunicipalAcquisition(fetcher, options));

        var scheduledAt = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);
        var result = await pipeline.RunAsync(source, scheduledAt, CancellationToken.None);
        var alreadyRun = await pipeline.RunAsync(source, scheduledAt.AddHours(1), CancellationToken.None);

        Assert.Equal("completed", result.Status);
        Assert.Equal("duplicate", alreadyRun.Status);
        Assert.Equal(4, result.Fetched);
        Assert.Equal(3, result.Accepted);
        Assert.Equal(new[] { "/events", "/sitemap.xml", "/events/page2", "/events/sitemap-event" }, handler.RequestPaths);

        options.MunicipalSources[source.Id.ToString("D")].Rights.Storage = SourceRightStatus.Pending;
        var blocked = await pipeline.RunAsync(source, scheduledAt.AddHours(3), CancellationToken.None);
        Assert.Equal("municipal_rights_not_approved", blocked.ErrorCode);
        Assert.Equal(4, handler.RequestCount);
    }

    [Fact]
    public void Discovery_proposes_only_same_origin_pending_candidates()
    {
        var body = Encoding.UTF8.GetBytes("""
            <urlset><url><loc>/events#today</loc></url><url><loc>/events</loc></url>
            <url><loc>https://other.example.test/events</loc></url></urlset>
            """);
        var candidate = Assert.Single(SourceDiscovery.FromSitemap(body, new Uri("https://city.example.test/sitemap.xml")));
        Assert.Equal("https://city.example.test/events", candidate.Url.AbsoluteUri);
        Assert.Equal("pending", candidate.Status);
        Assert.Equal(SourceRightStatus.Pending, candidate.Rights.Access);
        Assert.Equal(SourceRightStatus.Pending, candidate.Rights.Republication);
    }

    private static HttpResponseMessage DocumentResponse(string text, string contentType) =>
        new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, contentType) };

    private static string MunicipalEvent(string title) =>
        $"""
        <article class="event"><h2>{title}</h2><time>2026. augusztus 1. 10:00</time>
        <div class="venue" data-longitude="19.04" data-latitude="47.5">Fixture venue</div></article>
        """;

    [Fact]
    public async Task Safe_fetcher_rejects_redirect_to_non_allowlisted_host()
    {
        var options = NetworkOptions();
        var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
        [
            new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri("https://169.254.169.254/latest/meta-data/") }
            }
        ]));
        var fetcher = new SafeSourcePayloadFetcher(
            new HttpClient(handler),
            options,
            NullLogger<SafeSourcePayloadFetcher>.Instance);

        var error = await Assert.ThrowsAsync<SourceFetchException>(
            () => fetcher.FetchAsync(CreateSource(accessMethod: "https"), CancellationToken.None));

        Assert.Equal("redirect_host_not_allowlisted", error.Code);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task Safe_fetcher_does_not_retry_before_an_excessive_retry_after()
    {
        var options = NetworkOptions();
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(2));
        var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>([response]));
        var fetcher = new SafeSourcePayloadFetcher(
            new HttpClient(handler),
            options,
            NullLogger<SafeSourcePayloadFetcher>.Instance);

        var error = await Assert.ThrowsAsync<SourceFetchException>(
            () => fetcher.FetchAsync(CreateSource(accessMethod: "https"), CancellationToken.None));

        Assert.Equal("retry_after_exceeds_limit", error.Code);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task Safe_fetcher_rejects_content_larger_than_configured_limit()
    {
        var options = NetworkOptions();
        options.MaximumPayloadBytes = 10;
        var handler = new QueueHttpHandler(new Queue<HttpResponseMessage>(
        [
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[11])
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/json") }
                }
            }
        ]));
        var fetcher = new SafeSourcePayloadFetcher(
            new HttpClient(handler),
            options,
            NullLogger<SafeSourcePayloadFetcher>.Instance);

        var error = await Assert.ThrowsAsync<SourceFetchException>(
            () => fetcher.FetchAsync(CreateSource(accessMethod: "https"), CancellationToken.None));

        Assert.Equal("payload_too_large", error.Code);
    }

    [Fact]
    public async Task Secure_handler_rejects_private_dns_resolution_before_connecting()
    {
        var options = NetworkOptions();
        var handler = SecureHttpHandlerFactory.Create(options, new StaticResolver(IPAddress.Loopback));
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetAsync("https://events.example.test/"));
    }

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("192.168.1.2", false)]
    [InlineData("8.8.8.8", true)]
    public void Public_address_filter_rejects_local_and_private_ip_ranges(string address, bool expected) =>
        Assert.Equal(expected, SourcePolicy.IsPublicAddress(IPAddress.Parse(address)));

    private static IngestionPipeline CreatePipeline(
        DataEngineOptions options,
        IIngestionStore store,
        ISourcePayloadFetcher fetcher) =>
        new(
            new SourcePolicy(options),
            fetcher,
            new SourceAdapterRegistry([new ApiJsonAdapter()]),
            new MemoryPayloadStore(),
            store,
            NullLogger<IngestionPipeline>.Instance);

    private static DataEngineOptions FixtureOptions() => new()
    {
        Enabled = true,
        FixtureModeEnabled = true,
        NetworkFetchEnabled = false
    };

    private static DataEngineOptions NetworkOptions() => new()
    {
        Enabled = true,
        NetworkFetchEnabled = true,
        AllowedHosts = ["events.example.test"],
        MaxRetries = 1
    };

    private static DataSource CreateSource(
        Guid? id = null,
        bool enabled = true,
        string accessMethod = "fixture") =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            Name = "Fixture source",
            OriginUrl = accessMethod == "fixture"
                ? "fixture://events.example.test/feed"
                : "https://events.example.test/feed",
            AdapterType = "api",
            AccessMethod = accessMethod,
            ApprovalStatus = "approved",
            Enabled = enabled,
            RequestBudget = 100,
            MonthlyCostCap = 10,
            Owner = "tests",
            LegalBasis = "synthetic fixture only",
            LicenseUrl = "https://license.example.test/terms",
            Attribution = "Synthetic fixture",
            RobotsPolicy = accessMethod == "fixture" ? "No external requests" : "allowed",
            ReviewedAt = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero)
        };

    private static byte[] JsonPayload(object value) => JsonSerializer.SerializeToUtf8Bytes(value);

    private static object EventJson(string id, string title) => new
    {
        id,
        name = title,
        startDate = "2026-08-01T10:00:00+01:00",
        endDate = "2026-08-01T11:00:00+01:00",
        description = "Fixture only",
        location = new
        {
            name = "Synthetic venue",
            geo = new { latitude = 47.5, longitude = 19.04 }
        }
    };

    private sealed class CountingFetcher(byte[] content) : ISourcePayloadFetcher
    {
        public int Calls { get; private set; }

        public Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new SourcePayload(content, "application/json", FixtureUri, 1));
        }
    }

    private sealed class FailingFetcher : ISourcePayloadFetcher
    {
        public Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken) =>
            Task.FromException<SourcePayload>(new SourceFetchException("fixture_fetch_failed"));
    }

    private sealed class ConcurrencyFetcher(byte[] content) : ISourcePayloadFetcher
    {
        private int active;
        private int maximumActive;

        public int MaximumActive => maximumActive;

        public async Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken)
        {
            var current = Interlocked.Increment(ref active);
            int previous;
            do
            {
                previous = maximumActive;
                if (previous >= current)
                {
                    break;
                }
            }
            while (Interlocked.CompareExchange(ref maximumActive, current, previous) != previous);

            try
            {
                await Task.Delay(20, cancellationToken);
                return new SourcePayload(content, "application/json", FixtureUri, 1);
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        }
    }

    private sealed class MemoryPayloadStore : IRawPayloadStore
    {
        public Task<string> PutAsync(string sha256, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
            Task.FromResult($"sha256/{sha256[..2]}/{sha256}");
    }

    private sealed class MemoryIngestionStore : IIngestionStore
    {
        private readonly HashSet<(Guid SourceId, string CorrelationId)> idempotency = [];
        private readonly HashSet<string> fingerprints = [];

        public List<StagingRecord> StagingRecords { get; } = [];
        public List<ScrapeRun> CompletedRuns { get; } = [];

        public Task<IReadOnlyList<DataSource>> GetEligibleSourcesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DataSource>>([]);

        public Task<bool> IsWithinBudgetAsync(DataSource source, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<bool> TryStartRunAsync(ScrapeRun run, CancellationToken cancellationToken) =>
            Task.FromResult(idempotency.Add((run.SourceId, run.IdempotencyKey!)));

        public Task AddRawImportAsync(RawImport rawImport, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<bool> HasFingerprintAsync(string fingerprint, CancellationToken cancellationToken) =>
            Task.FromResult(fingerprints.Contains(fingerprint));

        public Task<bool> TryAddStagingRecordAsync(
            StagingRecord stagingRecord,
            CancellationToken cancellationToken)
        {
            if (stagingRecord.Status == "pending" && !fingerprints.Add(stagingRecord.Fingerprint))
            {
                return Task.FromResult(false);
            }

            StagingRecords.Add(stagingRecord);
            return Task.FromResult(true);
        }

        public Task CompleteRunAsync(ScrapeRun run, CancellationToken cancellationToken)
        {
            CompletedRuns.Add(run);
            return Task.CompletedTask;
        }
    }

    private sealed class QueueHttpHandler(Queue<HttpResponseMessage> responses) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public List<string> RequestPaths { get; } = [];
        public string? LastIfNoneMatch { get; private set; }
        public DateTimeOffset? LastIfModifiedSince { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            RequestPaths.Add(request.RequestUri!.AbsolutePath);
            LastIfNoneMatch = request.Headers.IfNoneMatch.SingleOrDefault()?.Tag;
            LastIfModifiedSince = request.Headers.IfModifiedSince;
            return Task.FromResult(responses.Dequeue());
        }
    }

    private sealed class StaticResolver(params IPAddress[] addresses) : IHostAddressResolver
    {
        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
            Task.FromResult(addresses);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };
}
