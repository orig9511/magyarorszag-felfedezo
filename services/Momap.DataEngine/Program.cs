using Momap.DataEngine;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Publication;
using Momap.DataEngine.Persistence;
using Momap.Infrastructure;
using Momap.Infrastructure.Persistence;

if (OfflineCommands.Matches(args.FirstOrDefault()))
{
    Environment.ExitCode = await OfflineCommands.RunAsync(args, CancellationToken.None);
    return;
}

var builder = Host.CreateApplicationBuilder(args);

var options = builder.Configuration.GetSection(DataEngineOptions.SectionName).Get<DataEngineOptions>()
    ?? new DataEngineOptions();
if (bool.TryParse(builder.Configuration["MOMAP_SCRAPING_NETWORK_ENABLED"], out var legacyNetworkFlag))
{
    options.NetworkFetchEnabled = legacyNetworkFlag;
}

if (!options.IsValid())
{
    throw new InvalidOperationException("Momap:DataEngine contains invalid bounds or paths.");
}

builder.Services.AddSingleton(options);
builder.Services.AddSingleton(new SourcePolicy(options));
builder.Services.AddSingleton<IHostAddressResolver, SystemHostAddressResolver>();
builder.Services.AddSingleton(serviceProvider =>
{
    var resolver = serviceProvider.GetRequiredService<IHostAddressResolver>();
    var handler = SecureHttpHandlerFactory.Create(options, resolver);
    return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
});
builder.Services.AddSingleton<SafeSourcePayloadFetcher>();
builder.Services.AddSingleton<ISourcePayloadFetcher>(services => services.GetRequiredService<SafeSourcePayloadFetcher>());
builder.Services.AddSingleton<MunicipalAcquisition>();
var disabledPaidAdapters = new DisabledPaidAdapters();
builder.Services.AddSingleton<IFirecrawlAdapter>(disabledPaidAdapters);
builder.Services.AddSingleton<IPlaywrightAdapter>(disabledPaidAdapters);
builder.Services.AddSingleton<IRawPayloadStore, LocalRawPayloadStore>();
builder.Services.AddSingleton<IEventSourceAdapter, ApiJsonAdapter>();
builder.Services.AddSingleton<IEventSourceAdapter, RssAdapter>();
builder.Services.AddSingleton<IEventSourceAdapter, IcsAdapter>();
builder.Services.AddSingleton<IEventSourceAdapter, JsonLdAdapter>();
builder.Services.AddSingleton<IEventSourceAdapter, HtmlJsonLdAdapter>();
builder.Services.AddSingleton<ISourceAdapterRegistry, SourceAdapterRegistry>();

if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Momap")))
{
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddScoped<IIngestionStore, EfIngestionStore>();
    builder.Services.AddScoped<IngestionPipeline>();
    builder.Services.AddScoped<IngestionAdminQueries>();
    builder.Services.AddScoped<EventQualityService>();
    builder.Services.AddScoped<SnapshotPublisher>();
    builder.Services.AddSingleton<ISnapshotManifestStorage>(
        new LocalSnapshotManifestStorage(options.SnapshotDirectory));
}

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
