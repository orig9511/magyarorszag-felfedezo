using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Momap.Application.Abstractions;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.Api.Endpoints;

public sealed record UpdateDataSourcePolicyRequest(
    string AdapterType,
    string AccessMethod,
    string LegalBasis,
    string LicenseUrl,
    string Attribution,
    string RobotsPolicy,
    int RequestBudget,
    decimal MonthlyCostCap,
    string Owner);

public sealed record SetDataSourceEnabledRequest(bool Enabled);
public sealed record RejectDataSourceRequest(string ReasonCode);

public static class AdminOperationsEndpoints
{
    public static IEndpointRouteBuilder MapAdminOperationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var sources = endpoints.MapGroup("/api/admin/sources").WithTags("Admin sources")
            .RequireAuthorization("MomapAdminMfa");
        sources.MapGet("/", ListSourcesAsync);
        sources.MapGet("/{sourceId:guid}", GetSourceAsync);
        sources.MapPut("/{sourceId:guid}/policy", UpdatePolicyAsync);
        sources.MapPost("/{sourceId:guid}/approve", ApproveSourceAsync);
        sources.MapPost("/{sourceId:guid}/reject", RejectSourceAsync);
        sources.MapPut("/{sourceId:guid}/enabled", SetEnabledAsync);

        var runs = endpoints.MapGroup("/api/admin/runs").WithTags("Admin runs")
            .RequireAuthorization("MomapAdminMfa");
        runs.MapGet("/", ListRunsAsync);
        return endpoints;
    }

    private static async Task<IResult> ListSourcesAsync(
        MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var sources = await db.DataSources.AsNoTracking()
            .OrderBy(source => source.Name)
            .Select(source => new
            {
                source.Id,
                source.Name,
                OriginHost = source.OriginUrl,
                source.AdapterType,
                source.AccessMethod,
                source.ApprovalStatus,
                source.Enabled,
                source.RequestBudget,
                source.MonthlyCostCap,
                source.Owner,
                source.LegalBasis,
                source.LicenseUrl,
                source.Attribution,
                source.RobotsPolicy,
                source.ReviewedAt
            })
            .ToListAsync(cancellationToken);
        return Results.Ok(sources);
    }

    private static async Task<IResult> GetSourceAsync(
        Guid sourceId,
        MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var source = await db.DataSources.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == sourceId, cancellationToken);
        return source is null ? Results.NotFound() : Results.Ok(source);
    }

    private static async Task<IResult> UpdatePolicyAsync(
        Guid sourceId,
        UpdateDataSourcePolicyRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        if (!IsValidPolicy(request)) return Results.BadRequest();
        var source = await db.DataSources.SingleOrDefaultAsync(item => item.Id == sourceId, cancellationToken);
        if (source is null) return Results.NotFound();

        source.AdapterType = request.AdapterType.Trim();
        source.AccessMethod = request.AccessMethod.Trim();
        source.LegalBasis = request.LegalBasis.Trim();
        source.LicenseUrl = request.LicenseUrl.Trim();
        source.Attribution = request.Attribution.Trim();
        source.RobotsPolicy = request.RobotsPolicy.Trim();
        source.RequestBudget = request.RequestBudget;
        source.MonthlyCostCap = request.MonthlyCostCap;
        source.Owner = request.Owner.Trim();
        source.ApprovalStatus = "draft";
        source.Enabled = false;
        source.ReviewedAt = null;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(db, context, sourceId, "data_source_policy_updated", clock, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ApproveSourceAsync(
        Guid sourceId,
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var source = await db.DataSources.SingleOrDefaultAsync(item => item.Id == sourceId, cancellationToken);
        if (source is null) return Results.NotFound();
        if (source.ApprovalStatus != "draft" ||
            source.RequestBudget < 0 ||
            source.MonthlyCostCap < 0 ||
            string.IsNullOrWhiteSpace(source.LegalBasis) ||
            string.IsNullOrWhiteSpace(source.RobotsPolicy))
        {
            return Results.Conflict();
        }
        source.ApprovalStatus = "approved";
        source.ReviewedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(db, context, sourceId, "data_source_approved", clock, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> RejectSourceAsync(
        Guid sourceId,
        RejectDataSourceRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        if (request.ReasonCode.Length > 128) return Results.BadRequest();
        var source = await db.DataSources.SingleOrDefaultAsync(item => item.Id == sourceId, cancellationToken);
        if (source is null) return Results.NotFound();
        source.ApprovalStatus = "rejected";
        source.Enabled = false;
        source.ReviewedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(db, context, sourceId, "data_source_rejected", clock, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> SetEnabledAsync(
        Guid sourceId,
        SetDataSourceEnabledRequest request,
        HttpContext context,
        IAntiforgery antiforgery,
        MomapDbContext db,
        IClock clock,
        CancellationToken cancellationToken)
    {
        var invalid = await ValidateAntiforgeryAsync(context, antiforgery);
        if (invalid is not null) return invalid;
        var source = await db.DataSources.SingleOrDefaultAsync(item => item.Id == sourceId, cancellationToken);
        if (source is null) return Results.NotFound();
        if (request.Enabled && source.ApprovalStatus != "approved")
        {
            return Results.Conflict();
        }
        source.Enabled = request.Enabled;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(db, context, sourceId,
            request.Enabled ? "data_source_enabled" : "data_source_disabled",
            clock, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ListRunsAsync(
        string? sourceId,
        string? status,
        MomapDbContext db,
        CancellationToken cancellationToken)
    {
        var query = db.ScrapeRuns.AsNoTracking();
        if (Guid.TryParse(sourceId, out var sourceGuid))
        {
            query = query.Where(run => run.SourceId == sourceGuid);
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(run => run.Status == status);
        }
        var runs = await query.OrderByDescending(run => run.StartedAt)
            .Take(200)
            .Select(run => new
            {
                run.Id,
                run.SourceId,
                run.StartedAt,
                run.CompletedAt,
                run.Status,
                run.Fetched,
                run.Parsed,
                run.Accepted,
                run.Quarantined,
                run.Deduped,
                run.ErrorCode,
                run.CostEstimate
            })
            .ToListAsync(cancellationToken);
        return Results.Ok(runs);
    }

    private static bool IsValidPolicy(UpdateDataSourcePolicyRequest request) =>
        request.AdapterType.Length <= 64 &&
        request.AccessMethod.Length <= 64 &&
        request.LegalBasis.Length <= 512 &&
        request.LicenseUrl.Length <= 2048 &&
        request.Attribution.Length <= 512 &&
        request.RobotsPolicy.Length <= 512 &&
        request.Owner.Length <= 256 &&
        request.RequestBudget >= 0 &&
        request.MonthlyCostCap >= 0;

    private static async Task AuditAsync(
        MomapDbContext db,
        HttpContext context,
        Guid sourceId,
        string action,
        IClock clock,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var actorId))
        {
            return;
        }
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorId = actorId,
            Action = action,
            EntityKind = "data_source",
            EntityId = sourceId,
            OccurredAt = clock.UtcNow,
            CorrelationId = context.TraceIdentifier
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<IResult?> ValidateAntiforgeryAsync(HttpContext context, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
            return null;
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest("Invalid or missing anti-forgery token.");
        }
    }
}
