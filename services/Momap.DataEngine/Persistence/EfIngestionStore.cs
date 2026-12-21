using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Ingestion;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using Npgsql;

namespace Momap.DataEngine.Persistence;

public sealed class EfIngestionStore(MomapDbContext db) : IIngestionStore
{
    public async Task<IReadOnlyList<DataSource>> GetEligibleSourcesAsync(CancellationToken cancellationToken) =>
        await db.DataSources.AsNoTracking()
            .Where(source =>
                source.Enabled &&
                source.ApprovalStatus == "approved" &&
                source.AccessMethod == "https")
            .OrderBy(source => source.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> IsWithinBudgetAsync(
        DataSource source,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (source.RequestBudget <= 0)
        {
            return false;
        }

        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var monthlyRuns = db.ScrapeRuns.Where(run => run.SourceId == source.Id && run.StartedAt >= monthStart);
        var requestCount = await monthlyRuns.CountAsync(cancellationToken);
        if (requestCount >= source.RequestBudget)
        {
            return false;
        }

        var cost = await monthlyRuns.SumAsync(run => (decimal?)run.CostEstimate, cancellationToken) ?? 0;
        return cost <= source.MonthlyCostCap;
    }

    public async Task<bool> TryStartRunAsync(ScrapeRun run, CancellationToken cancellationToken)
    {
        db.ScrapeRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (
            exception.GetBaseException() is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_scrape_runs_source_idempotency"
            })
        {
            db.Entry(run).State = EntityState.Detached;
            return false;
        }
    }

    public async Task AddRawImportAsync(RawImport rawImport, CancellationToken cancellationToken)
    {
        db.RawImports.Add(rawImport);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> HasFingerprintAsync(string fingerprint, CancellationToken cancellationToken) =>
        db.StagingRecords.AnyAsync(
            record => record.Fingerprint == fingerprint && record.Status == "pending",
            cancellationToken);

    public async Task<bool> TryAddStagingRecordAsync(
        StagingRecord stagingRecord,
        CancellationToken cancellationToken)
    {
        db.StagingRecords.Add(stagingRecord);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (
            exception.GetBaseException() is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_staging_records_pending_fingerprint"
            })
        {
            db.Entry(stagingRecord).State = EntityState.Detached;
            return false;
        }
    }

    public async Task CompleteRunAsync(ScrapeRun run, CancellationToken cancellationToken)
    {
        db.ScrapeRuns.Update(run);
        await db.SaveChangesAsync(cancellationToken);
    }
}
