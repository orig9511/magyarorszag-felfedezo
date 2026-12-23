using System.Net;
using Microsoft.EntityFrameworkCore;
using Momap.Infrastructure.Persistence;
using Npgsql;

namespace Momap.IntegrationTests;

public sealed class PostgisDatabaseFixture : IAsyncLifetime
{
    private readonly string _connectionString;

    public PostgisDatabaseFixture()
    {
        var configuredConnection = Environment.GetEnvironmentVariable("MOMAP_TEST_DB");
        if (string.IsNullOrWhiteSpace(configuredConnection))
        {
            throw new InvalidOperationException(
                "Set MOMAP_TEST_DB to an isolated loopback PostGIS database named momap_test_* before running integration tests.");
        }

        var connection = new NpgsqlConnectionStringBuilder(configuredConnection);
        var host = connection.Host;
        var database = connection.Database;
        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(database) ||
            !IsLoopbackHost(host) ||
            !database.StartsWith("momap_test_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Integration tests may only connect to a loopback database whose name begins with momap_test_.");
        }

        _connectionString = connection.ConnectionString;
        Options = new DbContextOptionsBuilder<MomapDbContext>()
            .UseNpgsql(_connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;
    }

    public DbContextOptions<MomapDbContext> Options { get; }
    public string ConnectionString => _connectionString;

    public async Task InitializeAsync()
    {
        await using var context = new MomapDbContext(Options);
        await context.Database.MigrateAsync();
        await SyntheticFixtureSeeder.SeedAsync(context);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static bool IsLoopbackHost(string host)
    {
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);
    }
}
