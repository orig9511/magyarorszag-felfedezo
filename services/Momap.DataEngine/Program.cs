using System.Text.Json;
using Momap.DataEngine;
using Momap.DataEngine.Administration;
using Momap.DataEngine.Catalog;
using Momap.DataEngine.GeospatialImport;
using Momap.DataEngine.Ingestion;
using Momap.DataEngine.Publication;
using Momap.DataEngine.Persistence;
using Momap.Infrastructure;
using Momap.Infrastructure.GeospatialImport;
using Momap.Infrastructure.Persistence;

namespace Momap.DataEngine;

public static class DataEngineEntryPoint
{
    public static async Task<int> Main(string[] args)
    {
        if (args.FirstOrDefault() == "poi-batch")
        {
            return await PoiBatchCommand.RunAsync(args[1..], CancellationToken.None);
        }

        if (args.FirstOrDefault() == "event-batch")
        {
            return await EditorialEventBatch.RunAsync(args[1..], CancellationToken.None);
        }

        if (OfflineCommands.Matches(args.FirstOrDefault()))
        {
            return await OfflineCommands.RunAsync(args, CancellationToken.None);
        }

        if (string.Equals(args.FirstOrDefault(), "provision-admin", StringComparison.Ordinal))
        {
            var provisionBuilder = Host.CreateApplicationBuilder([]);
            provisionBuilder.Services.AddInfrastructure(provisionBuilder.Configuration);
            provisionBuilder.Services.AddDataProtection();
            provisionBuilder.Services.AddScoped<FirstAdminProvisioner>();
            using var provisionHost = provisionBuilder.Build();
            if (string.IsNullOrWhiteSpace(provisionBuilder.Configuration.GetConnectionString("Momap")))
            {
                Console.Error.WriteLine("ConnectionStrings:Momap is required for provision-admin.");
                return 2;
            }
            try
            {
                var request = FirstAdminProvisionCommand.Parse(args.Skip(1));
                var id = await FirstAdminProvisionCommand.RunAsync(
                    provisionHost.Services, request, CancellationToken.None);
                Console.WriteLine($"provision-admin: userId={id}");
                return 0;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or OperationCanceledException)
            {
                Console.Error.WriteLine($"provision-admin failed: {exception.Message}");
                return 78;
            }
        }

        const string ImportCommandName = "import-admin-boundaries";
        var importRequested = string.Equals(args.FirstOrDefault(), ImportCommandName, StringComparison.Ordinal);
        var healthRequested = string.Equals(args.FirstOrDefault(), "source-health", StringComparison.Ordinal);
        var builder = Host.CreateApplicationBuilder(importRequested || healthRequested ? [] : args);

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
            builder.Services.AddScoped<ISourceRunGate, PostgresSourceRunGate>();
            builder.Services.AddScoped<IngestionPipeline>();
            builder.Services.AddScoped<IngestionAdminQueries>();
            builder.Services.AddScoped<EventQualityService>();
            builder.Services.AddScoped<SnapshotPublisher>();
            builder.Services.AddScoped<AdministrativeGeoPackageImporter>();
            builder.Services.AddSingleton<ISnapshotManifestStorage>(
                new LocalSnapshotManifestStorage(options.SnapshotDirectory));
        }

        if (!importRequested && !healthRequested)
        {
            builder.Services.AddHostedService<Worker>();
        }

        using var host = builder.Build();

        if (healthRequested)
        {
            if (args.Length != 2 || !Guid.TryParseExact(args[1], "D", out var sourceId) || sourceId == Guid.Empty)
            {
                Console.Error.WriteLine("Usage: source-health <source-guid>.");
                return 2;
            }

            await using var scope = host.Services.CreateAsyncScope();
            var queries = scope.ServiceProvider.GetService<IngestionAdminQueries>();
            if (queries is null)
            {
                Console.Error.WriteLine("ConnectionStrings:Momap is required for source-health.");
                return 2;
            }

            var health = await queries.ReadHealthAsync(sourceId, CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(health, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            return 0;
        }

        if (importRequested)
        {
            if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Momap")))
            {
                Console.Error.WriteLine("ConnectionStrings:Momap is required for import-admin-boundaries.");
                return 2;
            }

            try
            {
                var request = AdministrativeGeoPackageImportCommand.Parse(args.Skip(1), builder.Configuration);
                await using var scope = host.Services.CreateAsyncScope();
                var importer = scope.ServiceProvider.GetRequiredService<AdministrativeGeoPackageImporter>();
                var result = await importer.ImportAsync(request);
                Console.WriteLine(
                    $"import-admin-boundaries: sha256={result.SourceSha256} processed={result.ProcessedCount} inserted={result.InsertCount} updated={result.UpdateCount} unchanged={result.UnchangedCount} deleted={result.DeleteCount}");
                return 0;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidDataException or IOException)
            {
                Console.Error.WriteLine($"import-admin-boundaries failed: {exception.Message}");
                return 1;
            }
        }

        host.Run();
        return 0;
    }
}
