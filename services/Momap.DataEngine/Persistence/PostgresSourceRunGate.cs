using System.Buffers.Binary;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Momap.DataEngine.Ingestion;
using Momap.Infrastructure.Persistence;
using Npgsql;

namespace Momap.DataEngine.Persistence;

public sealed class PostgresSourceRunGate(MomapDbContext db) : ISourceRunGate
{
    public async Task<IAsyncDisposable?> TryAcquireAsync(Guid sourceId, CancellationToken cancellationToken)
    {
        var configured = (NpgsqlConnection)db.Database.GetDbConnection();
        var connectionString = new NpgsqlConnectionStringBuilder(configured.ConnectionString)
        {
            // Dedicated session ensures PostgreSQL releases the lock even after a broken connection.
            Pooling = false,
            Enlist = false
        };
        // Clone the configured connection so Npgsql retains credentials and TLS settings even
        // when the public connection string has hidden the password after an earlier open.
        var connection = await configured.CloneWithAsync(connectionString.ConnectionString, cancellationToken);
        var acquired = false;
        try
        {
            await connection.OpenAsync(cancellationToken);
            var key = BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(sourceId.ToByteArray()));
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
            command.Parameters.AddWithValue("key", key);
            acquired = await command.ExecuteScalarAsync(cancellationToken) is true;
            return acquired ? connection : null;
        }
        finally
        {
            if (!acquired)
            {
                await connection.DisposeAsync();
            }
        }
    }
}
