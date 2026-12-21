using Microsoft.EntityFrameworkCore;

namespace Momap.Infrastructure.Persistence;

public sealed class MomapDbContext(DbContextOptions<MomapDbContext> options) : DbContext(options);
