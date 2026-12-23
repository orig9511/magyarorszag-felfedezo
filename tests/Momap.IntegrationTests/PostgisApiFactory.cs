using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Momap.Infrastructure.Persistence;

namespace Momap.IntegrationTests;

public sealed class PostgisApiFactory(string connectionString) : WebApplicationFactory<global::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Momap"] = connectionString
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<MomapDbContext>>();
            services.RemoveAll<MomapDbContext>();
            services.AddDbContext<MomapDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite()));
        });
    }
}
