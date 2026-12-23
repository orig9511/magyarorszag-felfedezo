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

public sealed record SourceAcquisitionHealth(
    DateTimeOffset? LastSuccessfulRun, int SuccessfulRuns, int FailedRuns, int CancelledRuns,
    IReadOnlyList<string> RecentFailureCodes);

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

    public async Task<SourceAcquisitionHealth> ReadHealthAsync(Guid sourceId, CancellationToken cancellationToken)
    {
        var runs = db.ScrapeRuns.AsNoTracking().Where(run => run.SourceId == sourceId && run.CompletedAt != null);
        var lastSuccessful = await runs.Where(run => run.Status == "completed")
            .MaxAsync(run => run.CompletedAt, cancellationToken);
        var sample = await runs.OrderByDescending(run => run.CompletedAt).ThenByDescending(run => run.Id)
            .Take(50)
            .Select(run => new { run.Status, run.ErrorCode })
            .ToListAsync(cancellationToken);
        return new SourceAcquisitionHealth(lastSuccessful,
            sample.Count(run => run.Status == "completed"),
            sample.Count(run => run.Status == "failed"),
            sample.Count(run => run.Status == "cancelled"),
            sample.Where(run => run.Status == "failed" && run.ErrorCode != null)
                .Select(run => run.ErrorCode!).Distinct(StringComparer.Ordinal).ToArray());
    }

    private static string HostOnly(string originUrl) =>
        Uri.TryCreate(originUrl, UriKind.Absolute, out var uri)
            ? uri.IdnHost
            : "invalid-source-url";
}
