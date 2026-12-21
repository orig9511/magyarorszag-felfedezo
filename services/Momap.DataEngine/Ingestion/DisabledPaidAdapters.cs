using Momap.Infrastructure.Persistence.Entities;

namespace Momap.DataEngine.Ingestion;

public sealed class DisabledPaidAdapters : IFirecrawlAdapter, IPlaywrightAdapter
{
    public Task<SourcePayload> FetchAsync(DataSource source, CancellationToken cancellationToken) =>
        Task.FromException<SourcePayload>(new SourceFetchException("paid_adapter_disabled"));
}
