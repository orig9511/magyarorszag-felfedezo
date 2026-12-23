using System.Diagnostics.Metrics;

namespace Momap.DataEngine.Ingestion;

internal static class IngestionMetrics
{
    private static readonly Meter Meter = new("Momap.DataEngine.Acquisition", "1.0");
    internal static readonly Counter<long> Requests = Meter.CreateCounter<long>("momap.acquisition.http.requests");
    internal static readonly Counter<long> Unchanged = Meter.CreateCounter<long>("momap.acquisition.http.unchanged");
    internal static readonly Counter<long> Runs = Meter.CreateCounter<long>("momap.acquisition.runs");
    internal static readonly Histogram<double> RunDuration = Meter.CreateHistogram<double>("momap.acquisition.run.duration", "ms");
}
