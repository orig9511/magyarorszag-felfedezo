using Microsoft.EntityFrameworkCore;
using Momap.Infrastructure.Persistence;

namespace Momap.DataEngine.Persistence;

public sealed record DataSourceAdminSummary(
    Guid Id,
    string Name,
    string OriginHost,
    string AdapterType,
    string ApprovalStatus,
    bool Enabled,
    int MonthlyRequestBudget,
    decimal MonthlyCostCap);

public sealed record ScrapeRunAdminSummary(
    Guid Id,
    Guid SourceId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string Status,
    int Fetched,
    int Parsed,
    int Accepted,
    int Quarantined,
    int Deduped,
    string? ErrorCode,
    decimal CostEstimate);

public sealed class IngestionAdminQueries(MomapDbContext db)
{
    public async Task<IReadOnlyList<DataSourceAdminSummary>> ListSourcesAsync(CancellationToken cancellationToken) =>
        await db.DataSources.AsNoTracking()
            .OrderBy(source => source.Name)
            .Select(source => new DataSourceAdminSummary(
                source.Id,
                source.Name,
                HostOnly(source.OriginUrl),
                source.AdapterType,
                source.ApprovalStatus,
                source.Enabled,
                source.RequestBudget,
                source.MonthlyCostCap))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ScrapeRunAdminSummary>> ListRunsAsync(
        Guid? sourceId,
        int limit,
        CancellationToken cancellationToken)
    {
        var boundedLimit = Math.Clamp(limit, 1, 200);
        var query = db.ScrapeRuns.AsNoTracking();
        if (sourceId is not null)
        {
            query = query.Where(run => run.SourceId == sourceId);
        }

        return await query
            .OrderByDescending(run => run.StartedAt)
            .Take(boundedLimit)
            .Select(run => new ScrapeRunAdminSummary(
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
                run.CostEstimate))
            .ToListAsync(cancellationToken);
    }

    private static string HostOnly(string originUrl) =>
        Uri.TryCreate(originUrl, UriKind.Absolute, out var uri)
            ? uri.IdnHost
            : "invalid-source-url";
}
