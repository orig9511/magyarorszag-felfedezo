using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Momap.Application.Abstractions;
using Momap.Infrastructure.Persistence;

namespace Momap.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IClock, SystemClock>();

        var connectionString = configuration.GetConnectionString("Momap");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<MomapDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite()));
        }

        return services;
    }

    private sealed class SystemClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
