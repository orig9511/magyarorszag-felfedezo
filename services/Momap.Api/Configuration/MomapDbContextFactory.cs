using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Momap.Infrastructure.Persistence;

namespace Momap.Api.Configuration;

public sealed class MomapDbContextFactory : IDesignTimeDbContextFactory<MomapDbContext>
{
    public MomapDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Momap");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set ConnectionStrings__Momap to an isolated development database before running EF design-time commands.");
        }

        var options = new DbContextOptionsBuilder<MomapDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options;

        return new MomapDbContext(options);
    }
}
