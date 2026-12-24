using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Momap.Api.Middleware;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.IntegrationTests;

[Collection("PostGIS")]
public sealed class ApiHealthTests(WebApplicationFactory<global::Program> factory)
    : IClassFixture<WebApplicationFactory<global::Program>>
{
    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_return_success(string path)
    {
        using var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/admin/sources")]
    [InlineData("/api/v1/admin/review")]
    public async Task Unapproved_legacy_admin_routes_are_not_routed(string path)
    {
        using var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Antiforgery_endpoint_is_available_and_session_endpoint_denies_anonymous()
    {
        using var antiforgery = await _client.GetAsync("/api/admin/auth/antiforgery");
        Assert.Equal(HttpStatusCode.OK, antiforgery.StatusCode);

        using var session = await _client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);
    }

    [Fact]
    public async Task Valid_correlation_id_is_returned_and_unknown_route_uses_problem_details()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/not-a-route");
        request.Headers.Add("X-Correlation-ID", "phase01-contract-1");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("phase01-contract-1", response.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("traceId", body);
    }

    [Fact]
    public async Task Correlation_id_is_returned_when_exception_handler_writes_http_500()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();

        await using var app = builder.Build();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.Run(static _ => throw new InvalidOperationException("Regression test exception."));
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/throws");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "phase01-error-1");

        using var response = await app.GetTestClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("phase01-error-1", response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
        Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task County_contracts_return_real_postgis_fixture_geojson_on_canonical_and_legacy_routes()
    {
        using var canonicalResponse = await _client.GetAsync("/api/v1/counties");
        using var legacyResponse = await _client.GetAsync("/api/counties");
        using var canonicalJson = await JsonDocument.ParseAsync(await canonicalResponse.Content.ReadAsStreamAsync());
        using var legacyJson = await JsonDocument.ParseAsync(await legacyResponse.Content.ReadAsStreamAsync());

        Assert.Equal(HttpStatusCode.OK, canonicalResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, legacyResponse.StatusCode);
        Assert.Equal(20, canonicalJson.RootElement.GetArrayLength());
        Assert.Equal(20, legacyJson.RootElement.GetArrayLength());
        Assert.Equal("MultiPolygon", canonicalJson.RootElement[0].GetProperty("geometry").GetProperty("type").GetString());
        Assert.True(canonicalJson.RootElement[0].GetProperty("geometry").GetProperty("coordinates").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Viewport_contracts_filter_published_pois_and_events_and_validate_aliases()
    {
        using var poisResponse = await _client.GetAsync(
            "/api/v1/pois/viewport?minLat=47.4&maxLat=47.6&minLng=19&maxLng=19.2&categories=attraction");
        using var poisJson = await JsonDocument.ParseAsync(await poisResponse.Content.ReadAsStreamAsync());

        Assert.Equal(HttpStatusCode.OK, poisResponse.StatusCode);
        Assert.Equal(1, poisJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("Synthetic Budapest test POI",
            poisJson.RootElement.GetProperty("items")[0].GetProperty("name").GetString());

        using var legacyEventsResponse = await _client.GetAsync(
            "/api/events/viewport?minLat=47.4&maxLat=47.6&minLon=19&maxLon=19.2&categories=test&dateFrom=2030-01-01T00:00:00Z&dateTo=2030-04-01T00:00:00Z");
        using var legacyEventsJson = await JsonDocument.ParseAsync(await legacyEventsResponse.Content.ReadAsStreamAsync());

        Assert.Equal(HttpStatusCode.OK, legacyEventsResponse.StatusCode);
        Assert.Equal(JsonValueKind.Array, legacyEventsJson.RootElement.ValueKind);
        Assert.Equal(1, legacyEventsJson.RootElement.GetArrayLength());

        using var invalidAliasResponse = await _client.GetAsync(
            "/api/pois/viewport?minLat=47.4&maxLat=47.6&minLng=19&minLon=19.5&maxLng=19.2");
        Assert.Equal(HttpStatusCode.BadRequest, invalidAliasResponse.StatusCode);

        using var injectionResponse = await _client.GetAsync(
            "/api/v1/pois/viewport?minLat=47.4&maxLat=47.6&minLng=19&maxLng=19.2&category=%27%20OR%201%3D1%20--");
        using var injectionJson = await JsonDocument.ParseAsync(await injectionResponse.Content.ReadAsStreamAsync());
        Assert.Equal(HttpStatusCode.OK, injectionResponse.StatusCode);
        Assert.Empty(injectionJson.RootElement.GetProperty("items").EnumerateArray());
    }

    [Theory]
    [InlineData("restaurant")]
    [InlineData("accommodation")]
    public async Task Commercial_poi_without_partner_entitlement_is_not_public(string category)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MomapDbContext>();
        var id = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070303");
        var poi = await db.Pois.SingleAsync(item => item.Id == id);
        var originalCategory = poi.Category;
        try
        {
            poi.Category = category;
            await db.SaveChangesAsync();

            using var response = await _client.GetAsync(
                $"/api/v1/pois/viewport?minLat=47.4&maxLat=47.6&minLng=19&maxLng=19.2&categories={category}");
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Empty(json.RootElement.GetProperty("items").EnumerateArray());

            using var detail = await _client.GetAsync($"/api/v1/pois/{id:D}");
            Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        }
        finally
        {
            poi.Category = originalCategory;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Public_map_queries_use_the_atomically_published_snapshot()
    {
        var snapshotId = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MomapDbContext>();
        db.SnapshotVersions.Add(new SnapshotVersion
        {
            Id = snapshotId,
            Version = $"phase05-api-{snapshotId:N}",
            State = "published",
            CreatedAt = DateTimeOffset.UtcNow,
            PublishedAt = DateTimeOffset.UtcNow,
            ManifestKey = $"snapshots/phase05-api-{snapshotId:N}.json",
            Checksum = new string('a', 64),
            RecordCount = 1
        });
        db.SnapshotItems.Add(new SnapshotItem
        {
            SnapshotId = snapshotId,
            EntityKind = "poi",
            EntityId = Guid.Parse("a0c1a8b7-8594-4a2d-b781-ef2f92070308")
        });
        await db.SaveChangesAsync();

        try
        {
            using var poisResponse = await _client.GetAsync(
                "/api/v1/pois/viewport?minLat=47.4&maxLat=47.6&minLng=19&maxLng=19.2");
            using var poisJson = await JsonDocument.ParseAsync(await poisResponse.Content.ReadAsStreamAsync());
            Assert.Equal(HttpStatusCode.OK, poisResponse.StatusCode);
            Assert.Empty(poisJson.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(
                $"phase05-api-{snapshotId:N}",
                poisJson.RootElement.GetProperty("snapshotVersion").GetString());

            using var eventResponse = await _client.GetAsync(
                "/api/v1/events/viewport?minLat=47.4&maxLat=47.6&minLng=19&maxLng=19.2&from=2030-01-01T00:00:00Z&to=2030-04-01T00:00:00Z");
            using var eventJson = await JsonDocument.ParseAsync(await eventResponse.Content.ReadAsStreamAsync());
            Assert.Equal(HttpStatusCode.OK, eventResponse.StatusCode);
            Assert.Empty(eventJson.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(
                $"phase05-api-{snapshotId:N}",
                eventJson.RootElement.GetProperty("snapshotVersion").GetString());
        }
        finally
        {
            db.SnapshotItems.RemoveRange(await db.SnapshotItems
                .Where(item => item.SnapshotId == snapshotId)
                .ToListAsync());
            db.SnapshotVersions.Remove(await db.SnapshotVersions.SingleAsync(item => item.Id == snapshotId));
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Settlement_cursor_paginates_and_event_detail_contains_its_published_occurrences()
    {
        using var firstPageResponse = await _client.GetAsync("/api/v1/settlements?limit=1");
        using var firstPage = await JsonDocument.ParseAsync(await firstPageResponse.Content.ReadAsStreamAsync());
        var firstItem = firstPage.RootElement.GetProperty("items")[0].GetProperty("id").GetString();
        var cursor = firstPage.RootElement.GetProperty("nextCursor").GetString();

        Assert.Equal(HttpStatusCode.OK, firstPageResponse.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(cursor));

        using var secondPageResponse = await _client.GetAsync(
            $"/api/v1/settlements?limit=1&cursor={Uri.EscapeDataString(cursor!)}");
        using var secondPage = await JsonDocument.ParseAsync(await secondPageResponse.Content.ReadAsStreamAsync());
        Assert.NotEqual(firstItem, secondPage.RootElement.GetProperty("items")[0].GetProperty("id").GetString());

        using var eventResponse = await _client.GetAsync(
            "/api/v1/events?from=2030-01-01T00:00:00Z&to=2030-04-01T00:00:00Z&category=test");
        using var eventJson = await JsonDocument.ParseAsync(await eventResponse.Content.ReadAsStreamAsync());
        Assert.Equal(HttpStatusCode.OK, eventResponse.StatusCode);
        Assert.Equal(2, eventJson.RootElement.GetProperty("items").GetArrayLength());

        var eventId = eventJson.RootElement.GetProperty("items")[0].GetProperty("id").GetString();
        using var detailResponse = await _client.GetAsync($"/api/v1/events/{eventId}");
        using var detailJson = await JsonDocument.ParseAsync(await detailResponse.Content.ReadAsStreamAsync());
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        Assert.Equal(2, detailJson.RootElement.GetProperty("occurrences").GetArrayLength());
    }
}
