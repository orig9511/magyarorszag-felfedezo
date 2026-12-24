using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Momap.Api.Endpoints;

public static class PublicApiEndpoints
{
    private const int DefaultPageSize = 200;
    private const int MaximumPageSize = 1000;
    private const double MaximumViewportSpan = 30;
    private static readonly GeometryFactory GeometryFactory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public static IEndpointRouteBuilder MapPublicApiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapRoutes(endpoints.MapGroup("/api/v1"), canonical: true);
        MapRoutes(endpoints.MapGroup("/api"), canonical: false);
        return endpoints;
    }

    private static void MapRoutes(RouteGroupBuilder routes, bool canonical)
    {
        routes.MapGet("/counties", GetCounties)
            .WithTags("Geography")
            .Produces<IReadOnlyList<CountyDto>>();
        routes.MapGet("/counties/{id}", GetCounty)
            .WithTags("Geography")
            .Produces<CountyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        routes.MapGet("/counties/{id}/geometry", GetCountyGeometry)
            .WithTags("Geography")
            .Produces<GeoJsonFeatureDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        routes.MapGet("/settlements", GetSettlements)
            .WithTags("Geography")
            .Produces<PageDto<SettlementDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
        var poiViewport = routes.MapGet("/pois/viewport", GetPoiViewport)
            .WithTags("Discovery")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        if (canonical)
        {
            poiViewport.Produces<PoiPageDto>();
        }
        else
        {
            poiViewport.Produces<IReadOnlyList<PoiDto>>();
        }
        routes.MapGet("/pois/{id}", GetPoi)
            .WithTags("Discovery")
            .Produces<PoiDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        var events = routes.MapGet("/events", GetEvents)
            .WithTags("Events")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        var eventViewport = routes.MapGet("/events/viewport", GetEventsInViewport)
            .WithTags("Events")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        if (canonical)
        {
            events.Produces<PageDto<EventDto>>();
            eventViewport.Produces<EventPageDto>();
        }
        else
        {
            events.Produces<IReadOnlyList<EventDto>>();
            eventViewport.Produces<IReadOnlyList<EventDto>>();
        }
        routes.MapGet("/events/upcoming/{countyId}", GetUpcomingEvents)
            .WithTags("Events")
            .Produces<IReadOnlyList<EventDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
        routes.MapGet("/events/{id}", GetEvent)
            .WithTags("Events")
            .Produces<EventDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        routes.MapGet("/guides/public/{slug}", GetGuide)
            .WithTags("Guides")
            .Produces<GuideDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        routes.MapGet("/guides/public/{slug}/places", GetGuidePlaces)
            .WithTags("Guides")
            .Produces<IReadOnlyList<GuidePlaceDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetCounties(
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var counties = await db.Counties.AsNoTracking()
            .OrderBy(county => county.Name)
            .ThenBy(county => county.Id)
            .Select(county => new
            {
                county.Id,
                county.Name,
                county.AdminCode,
                county.SourceName,
                county.LicenseRef,
                Geometry = county.DisplayGeometry ?? county.Geometry
            })
            .ToListAsync(cancellationToken);

        return Results.Ok(counties.Select(county => new CountyDto(
            county.Id,
            county.Name,
            null,
            county.AdminCode,
            true,
            $"{county.SourceName} — {county.LicenseRef}",
            ToGeoJson(county.Geometry),
            ToGeoJson(county.Geometry))));
    }

    private static async Task<IResult> GetCounty(
        string id,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var county = await db.Counties.AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.AdminCode,
                item.SourceName,
                item.LicenseRef,
                Geometry = item.DisplayGeometry ?? item.Geometry
            })
            .SingleOrDefaultAsync(cancellationToken);

        return county is null
            ? NotFound("County not found.")
            : Results.Ok(new CountyDto(
                county.Id,
                county.Name,
                null,
                county.AdminCode,
                true,
                $"{county.SourceName} — {county.LicenseRef}",
                ToGeoJson(county.Geometry),
                ToGeoJson(county.Geometry)));
    }

    private static async Task<IResult> GetCountyGeometry(
        string id,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var county = await db.Counties.AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.SourceName,
                item.LicenseRef,
                Geometry = item.DisplayGeometry ?? item.Geometry
            })
            .SingleOrDefaultAsync(cancellationToken);

        return county is null
            ? NotFound("County not found.")
            : Results.Ok(new GeoJsonFeatureDto(
                "Feature",
                county.Id,
                ToGeoJson(county.Geometry),
                new Dictionary<string, object?>
                {
                    ["name"] = county.Name,
                    ["attribution"] = $"{county.SourceName} — {county.LicenseRef}"
                }));
    }

    private static async Task<IResult> GetSettlements(
        string? countyId,
        string? q,
        string? cursor,
        int? limit,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryPageSize(limit, out var pageSize) || !TryNameCursor(cursor, out var after))
        {
            return BadRequest("Invalid pagination limit or cursor.");
        }

        if (q is { Length: > 200 })
        {
            return BadRequest("Search text must be 200 characters or fewer.");
        }

        var query = db.Settlements.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(countyId))
        {
            query = query.Where(item => item.CountyId == countyId);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var text = q.Trim().Normalize(System.Text.NormalizationForm.FormD);
            var unaccented = string.Concat(text.Where(character =>
                System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character) !=
                System.Globalization.UnicodeCategory.NonSpacingMark));
            var originalPattern = $"%{EscapeLike(q.Trim())}%";
            var foldedPattern = $"%{EscapeLike(unaccented)}%";
            query = query.Where(item => EF.Functions.ILike(item.Name, originalPattern, @"\") ||
                EF.Functions.ILike(item.NormalizedName, foldedPattern, @"\"));
        }

        if (after is not null)
        {
            query = query.Where(item =>
                item.Name.CompareTo(after.Name) > 0 ||
                (item.Name == after.Name && item.Id.CompareTo(after.Id) > 0));
        }

        var records = await query.OrderBy(item => item.Name).ThenBy(item => item.Id)
            .Take(pageSize + 1)
            .Select(item => new
            {
                item.Id,
                item.CountyId,
                item.Name,
                item.Code,
                item.Centroid
            })
            .ToListAsync(cancellationToken);

        var nextCursor = records.Count > pageSize
            ? EncodeCursor(records[pageSize - 1].Name, records[pageSize - 1].Id)
            : null;
        if (records.Count > pageSize)
        {
            records.RemoveAt(pageSize);
        }

        var rows = records.Select(item => new SettlementDto(
            item.Id,
            item.CountyId,
            item.Name,
            item.Code,
            ToGeoJson(item.Centroid))).ToList();
        return Results.Ok(new PageDto<SettlementDto>(rows, nextCursor));
    }

    private static async Task<IResult> GetPoiViewport(
        double? minLat,
        double? maxLat,
        double? minLng,
        double? maxLng,
        double? minLon,
        double? maxLon,
        string? countyId,
        string? category,
        string? categories,
        string? cursor,
        int? limit,
        HttpContext httpContext,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryViewport(minLat, maxLat, minLng, maxLng, minLon, maxLon, out var viewport) ||
            !TryPageSize(limit, out var pageSize) ||
            !TryNameCursor(cursor, out var after))
        {
            return BadRequest("Invalid viewport, pagination limit, or cursor.");
        }

        if (!TryCategories(category, categories, out var categoryFilter))
        {
            return BadRequest("Categories must contain no more than 20 values of at most 64 characters each.");
        }

        var snapshot = await GetPublishedSnapshotAsync(db, cancellationToken);
        var query = PublishedPois(db, snapshot?.Id)
            .Where(poi =>
                poi.Location.Intersects(viewport.Geometry));

        if (!string.IsNullOrWhiteSpace(countyId))
        {
            query = query.Where(poi => poi.CountyId == countyId);
        }

        if (categoryFilter.Length > 0)
        {
            query = query.Where(poi => categoryFilter.Contains(poi.Category));
        }

        if (after is not null)
        {
            query = query.Where(poi =>
                poi.Name.CompareTo(after.Name) > 0 ||
                (poi.Name == after.Name && poi.Id.CompareTo(after.Id) > 0));
        }

        var rows = await query.OrderBy(poi => poi.Name).ThenBy(poi => poi.Id)
            .Take(pageSize + 1)
            .Select(poi => new PoiRow(
                poi.Id,
                poi.Name,
                poi.Description,
                poi.Category,
                poi.Location,
                poi.CountyId))
            .ToListAsync(cancellationToken);
        var hasMore = rows.Count > pageSize;
        if (hasMore)
        {
            rows.RemoveAt(pageSize);
        }

        var items = await AddPoiProvenanceAsync(rows, db, cancellationToken);
        var nextCursor = hasMore ? EncodeCursor(rows[^1].Name, rows[^1].Id) : null;
        var page = new PoiPageDto(items, viewport.ToDto(), snapshot?.Version, nextCursor);

        return httpContext.Request.Path.StartsWithSegments("/api/v1")
            ? Results.Ok(page)
            : Results.Ok(items);
    }

    private static async Task<IResult> GetPoi(
        string id,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var poiId))
        {
            return BadRequest("POI id must be a UUID.");
        }

        var snapshot = await GetPublishedSnapshotAsync(db, cancellationToken);
        var poi = await PublishedPois(db, snapshot?.Id)
            .Where(item => item.Id == poiId)
            .Select(item => new PoiRow(
                item.Id,
                item.Name,
                item.Description,
                item.Category,
                item.Location,
                item.CountyId))
            .SingleOrDefaultAsync(cancellationToken);

        if (poi is null)
        {
            return NotFound("POI not found.");
        }

        var items = await AddPoiProvenanceAsync([poi], db, cancellationToken);
        return Results.Ok(items[0]);
    }

    private static async Task<IResult> GetEvents(
        string? from,
        string? to,
        string? dateFrom,
        string? dateTo,
        string? countyId,
        string? category,
        string? categories,
        string? q,
        string? cursor,
        int? limit,
        int? offset,
        HttpContext httpContext,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var startText = from ?? dateFrom;
        var endText = to ?? dateTo;
        if (!TryDateRange(startText, endText, null, out var start, out var end) ||
            !TryPageSize(limit, out var pageSize) ||
            !TryEventCursor(cursor, out var after) ||
            offset is < 0 or > 10000)
        {
            return BadRequest("Invalid event date range, pagination limit, cursor, or offset.");
        }

        if (!TryCategories(category, categories, out var categoryFilter) || q is { Length: > 200 })
        {
            return BadRequest("Invalid event category filter or search text.");
        }

        var snapshot = await GetPublishedSnapshotAsync(db, cancellationToken);
        var query = PublishedEvents(db, snapshot?.Id)
            .Where(item => item.StartAt >= start && item.StartAt <= end);

        if (!string.IsNullOrWhiteSpace(countyId))
        {
            query = query.Where(item => item.CountyId == countyId);
        }

        if (categoryFilter.Length > 0)
        {
            query = query.Where(item => categoryFilter.Contains(item.Category));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(item => EF.Functions.ILike(item.Title, $"%{q.Trim()}%"));
        }

        if (after is not null)
        {
            query = query.Where(item =>
                item.StartAt > after.StartAt ||
                (item.StartAt == after.StartAt && item.OccurrenceId.CompareTo(after.Id) > 0));
        }
        else if (offset.HasValue && !httpContext.Request.Path.StartsWithSegments("/api/v1"))
        {
            query = query.Skip(offset.Value);
        }

        var rows = await query.OrderBy(item => item.StartAt).ThenBy(item => item.OccurrenceId)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);
        var hasMore = rows.Count > pageSize;
        if (hasMore)
        {
            rows.RemoveAt(pageSize);
        }

        var items = await AddEventProvenanceAsync(rows, db, cancellationToken);
        var nextCursor = hasMore
            ? EncodeEventCursor(rows[^1].StartAt, rows[^1].OccurrenceId)
            : null;

        return httpContext.Request.Path.StartsWithSegments("/api/v1")
            ? Results.Ok(new PageDto<EventDto>(items, nextCursor))
            : Results.Ok(items);
    }

    private static async Task<IResult> GetEventsInViewport(
        double? minLat,
        double? maxLat,
        double? minLng,
        double? maxLng,
        double? minLon,
        double? maxLon,
        string? from,
        string? to,
        string? dateFrom,
        string? dateTo,
        string? countyId,
        string? category,
        string? categories,
        string? q,
        int? days,
        string? cursor,
        int? limit,
        HttpContext httpContext,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        if (!TryViewport(minLat, maxLat, minLng, maxLng, minLon, maxLon, out var viewport) ||
            !TryPageSize(limit, out var pageSize) ||
            !TryEventCursor(cursor, out var after) ||
            !TryDateRange(from ?? dateFrom, to ?? dateTo, days, out var start, out var end) ||
            !TryCategories(category, categories, out var categoryFilter) ||
            q is { Length: > 200 })
        {
            return BadRequest("Invalid viewport, date range, categories, pagination limit, or cursor.");
        }

        var snapshot = await GetPublishedSnapshotAsync(db, cancellationToken);
        var query = PublishedEvents(db, snapshot?.Id)
            .Where(item => item.StartAt >= start && item.StartAt <= end)
            .Where(item => item.Location.Intersects(viewport.Geometry));

        if (!string.IsNullOrWhiteSpace(countyId))
        {
            query = query.Where(item => item.CountyId == countyId);
        }

        if (categoryFilter.Length > 0)
        {
            query = query.Where(item => categoryFilter.Contains(item.Category));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(item => EF.Functions.ILike(item.Title, $"%{q.Trim()}%"));
        }

        if (after is not null)
        {
            query = query.Where(item =>
                item.StartAt > after.StartAt ||
                (item.StartAt == after.StartAt && item.OccurrenceId.CompareTo(after.Id) > 0));
        }

        var rows = await query.OrderBy(item => item.StartAt).ThenBy(item => item.OccurrenceId)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);
        var hasMore = rows.Count > pageSize;
        if (hasMore)
        {
            rows.RemoveAt(pageSize);
        }

        var items = await AddEventProvenanceAsync(rows, db, cancellationToken);
        var nextCursor = hasMore
            ? EncodeEventCursor(rows[^1].StartAt, rows[^1].OccurrenceId)
            : null;

        return httpContext.Request.Path.StartsWithSegments("/api/v1")
            ? Results.Ok(new EventPageDto(items, viewport.ToDto(), snapshot?.Version, nextCursor))
            : Results.Ok(items);
    }

    private static async Task<IResult> GetUpcomingEvents(
        string countyId,
        int? days,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        if (days is < 1 or > 90)
        {
            return BadRequest("days must be between 1 and 90.");
        }

        var start = DateTimeOffset.UtcNow;
        var end = start.AddDays(days ?? 7);
        var snapshot = await GetPublishedSnapshotAsync(db, cancellationToken);
        var rows = await PublishedEvents(db, snapshot?.Id)
            .Where(item => item.CountyId == countyId && item.StartAt >= start && item.StartAt <= end)
            .OrderBy(item => item.StartAt)
            .ThenBy(item => item.OccurrenceId)
            .Take(MaximumPageSize)
            .ToListAsync(cancellationToken);

        return Results.Ok(await AddEventProvenanceAsync(rows, db, cancellationToken));
    }

    private static async Task<IResult> GetEvent(
        string id,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var eventId))
        {
            return BadRequest("Event id must be a UUID.");
        }

        var snapshot = await GetPublishedSnapshotAsync(db, cancellationToken);
        var rows = await PublishedEvents(db, snapshot?.Id)
            .Where(item => item.EventId == eventId)
            .OrderBy(item => item.StartAt)
            .ThenBy(item => item.OccurrenceId)
            .Take(MaximumPageSize)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return NotFound("Event not found.");
        }

        var occurrences = await AddEventProvenanceAsync(rows, db, cancellationToken);
        return Results.Ok(occurrences[0] with
        {
            Occurrences = occurrences.SelectMany(item => item.Occurrences).ToArray()
        });
    }

    private static async Task<IResult> GetGuide(
        string slug,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var guide = await db.Guides.AsNoTracking()
            .Where(item => item.Slug == slug && item.Status == "published" && item.PublishedAt != null)
            .Select(item => new GuideDto(item.Slug, item.Title, item.PublishedAt))
            .SingleOrDefaultAsync(cancellationToken);

        return guide is null ? NotFound("Guide not found.") : Results.Ok(guide);
    }

    private static async Task<IResult> GetGuidePlaces(
        string slug,
        [FromServices] MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var guideId = await db.Guides.AsNoTracking()
            .Where(item => item.Slug == slug && item.Status == "published" && item.PublishedAt != null)
            .Select(item => (Guid?)item.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (guideId is null)
        {
            return NotFound("Guide not found.");
        }

        var placeRows = await (
            from guidePlace in db.GuidePlaces.AsNoTracking()
            join poi in db.Pois.AsNoTracking() on guidePlace.PoiId equals poi.Id
            where guidePlace.GuideId == guideId &&
                poi.LifecycleStatus == "published" &&
                poi.PublishedAt != null
            orderby guidePlace.Position, poi.Id
            select new
            {
                poi.Id,
                poi.Name,
                poi.Description,
                poi.Category,
                poi.Location,
                guidePlace.Position,
                guidePlace.Note
            })
            .Take(MaximumPageSize)
            .ToListAsync(cancellationToken);

        var places = placeRows.Select(item => new GuidePlaceDto(
            item.Id,
            item.Name,
            item.Description,
            item.Category,
            ToGeoJson(item.Location),
            item.Position,
            item.Note));
        return Results.Ok(places);
    }

    private static IQueryable<Poi> PublishedPois(MomapDbContext db, Guid? snapshotId)
    {
        var query = db.Pois.AsNoTracking()
            .Where(poi => poi.LifecycleStatus == "published" && poi.PublishedAt != null &&
                (poi.Category == "attraction" || poi.Category == "nature" || poi.Category == "other"));
        if (snapshotId is Guid id)
        {
            query = query.Where(poi => db.SnapshotItems.Any(snapshotItem =>
                snapshotItem.SnapshotId == id &&
                snapshotItem.EntityKind == "poi" &&
                snapshotItem.EntityId == poi.Id));
        }

        return query;
    }

    private static IQueryable<EventRow> PublishedEvents(MomapDbContext db, Guid? snapshotId) =>
        from occurrence in db.EventOccurrences.AsNoTracking()
        join item in db.Events.AsNoTracking() on occurrence.EventId equals item.Id
        join settlement in db.Settlements.AsNoTracking()
            on occurrence.SettlementId equals (Guid?)settlement.Id into settlementGroup
        from settlement in settlementGroup.DefaultIfEmpty()
        join venue in db.Pois.AsNoTracking()
            on occurrence.VenuePoiId equals (Guid?)venue.Id into venueGroup
        from venue in venueGroup.DefaultIfEmpty()
        where item.ModerationStatus == "approved" &&
            item.CanonicalStatus == "active" &&
            occurrence.Status == "scheduled" &&
        occurrence.PublishedAt != null &&
        (snapshotId == null || db.SnapshotItems.Any(snapshotItem =>
            snapshotItem.SnapshotId == snapshotId &&
            snapshotItem.EntityKind == "event_occurrence" &&
            snapshotItem.EntityId == occurrence.Id))
        select new EventRow
        {
            EventId = item.Id,
            OccurrenceId = occurrence.Id,
            Title = item.CanonicalTitle,
            Description = item.Description,
            Category = item.Category,
            StartAt = occurrence.StartAt,
            EndAt = occurrence.EndAt,
            Timezone = occurrence.Timezone,
            Location = occurrence.Location,
            CountyId = occurrence.CountyId,
            Settlement = settlement == null ? null : settlement.Name,
            Venue = venue == null ? null : venue.Name,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt
        };

    private static async Task<List<PoiDto>> AddPoiProvenanceAsync(
        IReadOnlyList<PoiRow> rows,
        MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToArray();
        var provenance = await (
            from poiSource in db.PoiSources.AsNoTracking()
            join source in db.DataSources.AsNoTracking() on poiSource.SourceId equals source.Id
            where ids.Contains(poiSource.PoiId) && source.ApprovalStatus == "approved"
            orderby poiSource.FirstSeen, poiSource.Id
            select new PoiProvenanceRow(
                poiSource.PoiId,
                source.Name,
                source.Id,
                source.Attribution,
                poiSource.Url))
            .ToListAsync(cancellationToken);
        var sourcesByPoi = provenance
            .GroupBy(source => source.PoiId)
            .ToDictionary(group => group.Key, group => group.First());

        return rows.Select(row =>
        {
            sourcesByPoi.TryGetValue(row.Id, out var source);
            return new PoiDto(
                row.Id,
                row.Name,
                row.Description,
                row.Category,
                ToGeoJson(row.Location),
                row.CountyId,
                source?.Name,
                source?.SourceId,
                false,
                source?.Attribution,
                null,
                source?.Url);
        }).ToList();
    }

    private static async Task<List<EventDto>> AddEventProvenanceAsync(
        IReadOnlyList<EventRow> rows,
        MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var eventIds = rows.Select(row => row.EventId).Distinct().ToArray();
        var provenance = await (
            from eventSource in db.EventSources.AsNoTracking()
            join source in db.DataSources.AsNoTracking() on eventSource.SourceId equals source.Id
            where eventIds.Contains(eventSource.EventId) && source.ApprovalStatus == "approved"
            orderby eventSource.FirstSeen, eventSource.Id
            select new EventProvenanceRow(eventSource.EventId, eventSource.Url ?? source.OriginUrl))
            .ToListAsync(cancellationToken);
        var sourcesByEvent = provenance
            .GroupBy(source => source.EventId)
            .ToDictionary(group => group.Key, group => group.First().Url);

        return rows.Select(row => new EventDto(
            row.EventId,
            row.Title,
            row.Description,
            row.Category,
            row.StartAt,
            row.EndAt,
            row.Venue,
            ToGeoJson(row.Location),
            row.CountyId,
            row.Settlement,
            null,
            sourcesByEvent.GetValueOrDefault(row.EventId),
            "scheduled",
            false,
            row.CreatedAt,
            row.UpdatedAt,
            [new EventOccurrenceDto(
                row.OccurrenceId,
                row.StartAt,
                row.EndAt,
                row.Timezone,
                row.CountyId,
                row.Settlement,
                ToGeoJson(row.Location))])).ToList();
    }

    private static async Task<SnapshotReference?> GetPublishedSnapshotAsync(
        MomapDbContext db,
        CancellationToken cancellationToken) =>
        await db.SnapshotVersions.AsNoTracking()
            .Where(snapshot => snapshot.State == "published" && snapshot.PublishedAt != null)
            .OrderByDescending(snapshot => snapshot.PublishedAt)
            .Select(snapshot => new SnapshotReference(snapshot.Id, snapshot.Version))
            .FirstOrDefaultAsync(cancellationToken);

    private static bool TryViewport(
        double? minLat,
        double? maxLat,
        double? minLng,
        double? maxLng,
        double? minLon,
        double? maxLon,
        out Viewport viewport)
    {
        viewport = default;
        if (!TryAlias(minLng, minLon, out var resolvedMinLng) ||
            !TryAlias(maxLng, maxLon, out var resolvedMaxLng) ||
            minLat is null || maxLat is null ||
            !double.IsFinite(minLat.Value) || !double.IsFinite(maxLat.Value) ||
            !double.IsFinite(resolvedMinLng) || !double.IsFinite(resolvedMaxLng) ||
            minLat.Value < -90 || maxLat.Value > 90 ||
            resolvedMinLng < -180 || resolvedMaxLng > 180 ||
            minLat.Value >= maxLat.Value || resolvedMinLng >= resolvedMaxLng ||
            maxLat.Value - minLat.Value > MaximumViewportSpan ||
            resolvedMaxLng - resolvedMinLng > MaximumViewportSpan)
        {
            return false;
        }

        var envelope = new Envelope(resolvedMinLng, resolvedMaxLng, minLat.Value, maxLat.Value);
        viewport = new Viewport(
            minLat.Value,
            resolvedMinLng,
            maxLat.Value,
            resolvedMaxLng,
            GeometryFactory.ToGeometry(envelope));
        return true;
    }

    private static bool TryAlias(double? canonical, double? legacy, out double value)
    {
        value = canonical ?? legacy ?? double.NaN;
        return double.IsFinite(value) &&
            (canonical is null || legacy is null || Math.Abs(canonical.Value - legacy.Value) < 0.000000001);
    }

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

    private static bool TryPageSize(int? requested, out int pageSize)
    {
        pageSize = requested ?? DefaultPageSize;
        return pageSize is >= 1 and <= MaximumPageSize;
    }

    private static bool TryCategories(string? category, string? categories, out string[] values)
    {
        values = [.. new[] { category, categories }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .SelectMany(value => value!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
        return values.Length <= 20 && values.All(value => value.Length <= 64);
    }

    private static bool TryDateRange(
        string? from,
        string? to,
        int? days,
        out DateTimeOffset start,
        out DateTimeOffset end)
    {
        start = DateTimeOffset.UtcNow;
        end = start.AddDays(days ?? 90);

        if (days is < 1 or > 90)
        {
            return false;
        }

        if (from is not null &&
            (!DateTimeOffset.TryParse(from, out start) || start.Offset != TimeSpan.Zero))
        {
            return false;
        }

        if (to is not null &&
            (!DateTimeOffset.TryParse(to, out end) || end.Offset != TimeSpan.Zero))
        {
            return false;
        }

        return start <= end && end - start <= TimeSpan.FromDays(90);
    }

    private static bool TryNameCursor(string? token, out NameCursor? cursor)
    {
        cursor = null;
        if (token is null)
        {
            return true;
        }

        try
        {
            cursor = JsonSerializer.Deserialize<NameCursor>(DecodeToken(token));
            return cursor is not null && cursor.Id != Guid.Empty && !string.IsNullOrWhiteSpace(cursor.Name);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryEventCursor(string? token, out EventCursor? cursor)
    {
        cursor = null;
        if (token is null)
        {
            return true;
        }

        try
        {
            cursor = JsonSerializer.Deserialize<EventCursor>(DecodeToken(token));
            return cursor is not null && cursor.Id != Guid.Empty && cursor.StartAt.Offset == TimeSpan.Zero;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string EncodeCursor(string name, Guid id) =>
        EncodeToken(JsonSerializer.SerializeToUtf8Bytes(new NameCursor(name, id)));

    private static string EncodeEventCursor(DateTimeOffset startAt, Guid id) =>
        EncodeToken(JsonSerializer.SerializeToUtf8Bytes(new EventCursor(startAt, id)));

    private static byte[] DecodeToken(string token)
    {
        var base64 = token.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '='));
    }

    private static string EncodeToken(byte[] token) =>
        Convert.ToBase64String(token).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static GeoJsonMultiPolygonDto ToGeoJson(MultiPolygon geometry)
    {
        var polygons = geometry.Geometries.Cast<Polygon>()
            .Select(polygon =>
            {
                var rings = new List<double[][]>
                {
                    ToCoordinates(polygon.ExteriorRing.Coordinates)
                };
                for (var index = 0; index < polygon.NumInteriorRings; index++)
                {
                    rings.Add(ToCoordinates(polygon.GetInteriorRingN(index).Coordinates));
                }

                return rings.ToArray();
            })
            .ToArray();

        return new GeoJsonMultiPolygonDto("MultiPolygon", polygons);
    }

    private static GeoJsonPointDto ToGeoJson(Point point) =>
        new("Point", [point.X, point.Y]);

    private static double[][] ToCoordinates(Coordinate[] coordinates) =>
        coordinates.Select(coordinate => new[] { coordinate.X, coordinate.Y }).ToArray();

    private static IResult BadRequest(string detail) =>
        Results.Problem(detail, statusCode: StatusCodes.Status400BadRequest);

    private static IResult NotFound(string detail) =>
        Results.Problem(detail, statusCode: StatusCodes.Status404NotFound);

    private sealed record NameCursor(string Name, Guid Id);
    private sealed record EventCursor(DateTimeOffset StartAt, Guid Id);
    private sealed record SnapshotReference(Guid Id, string Version);
    private sealed record PoiRow(Guid Id, string Name, string? Description, string Category, Point Location, string CountyId);
    private sealed record PoiProvenanceRow(Guid PoiId, string Name, Guid SourceId, string? Attribution, string? Url);
    private sealed record EventProvenanceRow(Guid EventId, string Url);
    private sealed class EventRow
    {
        public Guid EventId { get; init; }
        public Guid OccurrenceId { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Description { get; init; }
        public string Category { get; init; } = string.Empty;
        public DateTimeOffset StartAt { get; init; }
        public DateTimeOffset? EndAt { get; init; }
        public string Timezone { get; init; } = string.Empty;
        public Point Location { get; init; } = null!;
        public string CountyId { get; init; } = string.Empty;
        public string? Settlement { get; init; }
        public string? Venue { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset UpdatedAt { get; init; }
    }
    private readonly record struct Viewport(
        double MinLat,
        double MinLng,
        double MaxLat,
        double MaxLng,
        Geometry Geometry)
    {
        public ViewportDto ToDto() => new(MinLat, MinLng, MaxLat, MaxLng);
    }

    public sealed record CountyDto(
        string Id,
        string Name,
        string? NameEn,
        string Code,
        bool Active,
        string Attribution,
        GeoJsonMultiPolygonDto Geometry,
        GeoJsonMultiPolygonDto DisplayGeometry);
    public sealed record SettlementDto(Guid Id, string CountyId, string Name, string? Code, GeoJsonPointDto Centroid);
    public sealed record PoiDto(
        Guid Id,
        string Name,
        string? Description,
        string Category,
        GeoJsonPointDto Location,
        string CountyId,
        string? Source,
        Guid? SourceId,
        bool Sponsored,
        string? Attribution,
        string? Website,
        string? SourceUrl);
    public sealed record EventOccurrenceDto(
        Guid Id,
        DateTimeOffset StartTime,
        DateTimeOffset? EndTime,
        string Timezone,
        string CountyId,
        string? Settlement,
        GeoJsonPointDto Location);
    public sealed record EventDto(
        Guid Id,
        string Title,
        string? Description,
        string Category,
        DateTimeOffset StartTime,
        DateTimeOffset? EndTime,
        string? Venue,
        GeoJsonPointDto Location,
        string CountyId,
        string? Settlement,
        string? Performers,
        string? SourceUrl,
        string Status,
        bool Sponsored,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,
        IReadOnlyList<EventOccurrenceDto> Occurrences);
    public sealed record GuideDto(string Slug, string Title, DateTimeOffset? PublishedAt);
    public sealed record GuidePlaceDto(
        Guid Id,
        string Name,
        string? Description,
        string Category,
        GeoJsonPointDto Location,
        int Position,
        string? Note);
    public sealed record GeoJsonMultiPolygonDto(string Type, double[][][][] Coordinates);
    public sealed record GeoJsonPointDto(string Type, double[] Coordinates);
    public sealed record GeoJsonFeatureDto(
        string Type,
        string Id,
        GeoJsonMultiPolygonDto Geometry,
        IReadOnlyDictionary<string, object?> Properties);
    public sealed record ViewportDto(double MinLat, double MinLng, double MaxLat, double MaxLng);
    public sealed record PageDto<T>(IReadOnlyList<T> Items, string? NextCursor);
    public sealed record PoiPageDto(
        IReadOnlyList<PoiDto> Items,
        ViewportDto Viewport,
        string? SnapshotVersion,
        string? NextCursor);
    public sealed record EventPageDto(
        IReadOnlyList<EventDto> Items,
        ViewportDto Viewport,
        string? SnapshotVersion,
        string? NextCursor);
}
