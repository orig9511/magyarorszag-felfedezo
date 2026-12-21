using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Momap.Application.Abstractions;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace Momap.Infrastructure.GeospatialImport;

public sealed record AdministrativeGeoPackageImportRequest
{
    public const string OfficialSourceUrl =
        "https://inspire.lechnerkozpont.hu/inspire/atom/data/AdministrativeUnits2025.gpkg.zip";
    public const string OfficialLicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
    public static readonly Guid OfficialSourceId = Guid.Parse("ad871c50-c7e9-4c0a-a566-202612212025");

    public required string ExpectedSha256 { get; init; }
    public string? InputPath { get; init; }
    public bool DownloadOfficialSource { get; init; }
    public Guid SourceId { get; init; } = OfficialSourceId;
    public string DatasetName { get; init; } = "Administrative Units 2025";
    public string SourceUrl { get; init; } = OfficialSourceUrl;
    public string LicenseName { get; init; } = "CC BY 4.0";
    public string LicenseUrl { get; init; } = OfficialLicenseUrl;
    public string Owner { get; init; } = "Lechner Tudásközpont";
    public bool OwnerAuthorized { get; init; } = true;
    public string CountySourceVersion { get; init; } = "2025";
    public string NamespaceField { get; init; } = "namespace";
    public string NamespaceValue { get; init; } = "HU.AU.CY";
    public string AdminCodeField { get; init; } = "shn";
    public string NameField { get; init; } = "namn";
    public string? LayerName { get; init; }
    public int ExpectedFeatureCount { get; init; } = 20;
}

public sealed record AdministrativeGeoPackageImportResult(
    string SourceSha256,
    int ProcessedCount,
    int InsertCount,
    int UpdateCount,
    int UnchangedCount,
    int DeleteCount,
    DateTimeOffset ImportedAt);

public sealed class AdministrativeGeoPackageImporter(
    MomapDbContext dbContext,
    IClock clock,
    ILogger<AdministrativeGeoPackageImporter> logger)
{
    public const string ImporterVersion = "1.0.0";
    private const int SourceSrid = 23700;
    private const int TargetSrid = 4326;
    private const long MaximumArchiveBytes = 2L * 1024 * 1024 * 1024;
    private const long MaximumGeoPackageBytes = 8L * 1024 * 1024 * 1024;
    private const string GeometryOperations =
        "Polygon to MultiPolygon; Normalize; PostGIS coordinate transform";
    private static readonly Regex SqlIdentifierPattern =
        new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<AdministrativeGeoPackageImportResult> ImportAsync(
        AdministrativeGeoPackageImportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        var temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            $"momap-admin-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);

        try
        {
            var inputPath = request.DownloadOfficialSource
                ? await DownloadOfficialSourceAsync(request, temporaryDirectory, cancellationToken)
                : Path.GetFullPath(request.InputPath!);
            EnsureFileSize(
                inputPath,
                string.Equals(Path.GetExtension(inputPath), ".gpkg", StringComparison.OrdinalIgnoreCase)
                    ? MaximumGeoPackageBytes
                    : MaximumArchiveBytes);
            var fileSha256 = await ComputeSha256Async(inputPath, cancellationToken);
            if (!string.Equals(fileSha256, request.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Input SHA-256 mismatch; expected {request.ExpectedSha256}, received {fileSha256}.");
            }

            var geoPackagePath = await GetGeoPackagePathAsync(inputPath, temporaryDirectory, cancellationToken);
            ValidateGeoPackageSignature(geoPackagePath);
            var sourceRecords = ReadSourceRecords(geoPackagePath, request);
            if (sourceRecords.Count != request.ExpectedFeatureCount)
            {
                throw new InvalidDataException(
                    $"Expected {request.ExpectedFeatureCount} matching administrative features, found {sourceRecords.Count}.");
            }

            var transformedRecords = await TransformRecordsAsync(sourceRecords, cancellationToken);
            var result = await PersistImportAsync(
                request,
                fileSha256,
                transformedRecords,
                cancellationToken);

            logger.LogInformation(
                "Administrative GeoPackage import completed. SourceSha256={SourceSha256}, Processed={ProcessedCount}, Inserted={InsertCount}, Updated={UpdateCount}, Unchanged={UnchangedCount}, Deleted={DeleteCount}",
                result.SourceSha256,
                result.ProcessedCount,
                result.InsertCount,
                result.UpdateCount,
                result.UnchangedCount,
                result.DeleteCount);
            return result;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Administrative GeoPackage import failed.");
            throw;
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    private static void ValidateRequest(AdministrativeGeoPackageImportRequest request)
    {
        if (request.DownloadOfficialSource
                ? !string.IsNullOrWhiteSpace(request.InputPath)
                : string.IsNullOrWhiteSpace(request.InputPath))
        {
            throw new ArgumentException(
                "Provide exactly one local input path or enable the approved official-source download.",
                nameof(request));
        }

        if (request.DownloadOfficialSource &&
            !string.Equals(
                request.SourceUrl,
                AdministrativeGeoPackageImportRequest.OfficialSourceUrl,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Remote downloads are restricted to the owner-approved Lechner GeoPackage URL.",
                nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.ExpectedSha256) ||
            request.ExpectedSha256.Length != 64 ||
            !request.ExpectedSha256.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("Expected SHA-256 must contain exactly 64 hexadecimal characters.", nameof(request));
        }

        if (request.SourceId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.DatasetName) ||
            string.IsNullOrWhiteSpace(request.SourceUrl) ||
            string.IsNullOrWhiteSpace(request.LicenseName) ||
            string.IsNullOrWhiteSpace(request.LicenseUrl) ||
            string.IsNullOrWhiteSpace(request.Owner) ||
            string.IsNullOrWhiteSpace(request.NamespaceField) ||
            string.IsNullOrWhiteSpace(request.NamespaceValue) ||
            string.IsNullOrWhiteSpace(request.AdminCodeField) ||
            string.IsNullOrWhiteSpace(request.NameField) ||
            request.ExpectedFeatureCount <= 0)
        {
            throw new ArgumentException("Administrative GeoPackage import metadata is incomplete.", nameof(request));
        }
    }

    private static async Task<string> DownloadOfficialSourceAsync(
        AdministrativeGeoPackageImportRequest request,
        string temporaryDirectory,
        CancellationToken cancellationToken)
    {
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            UseCookies = false
        };
        using var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(3)
        };
        using var response = await client.GetAsync(
            request.SourceUrl,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > MaximumArchiveBytes)
        {
            throw new InvalidDataException("The remote archive exceeds the configured size limit.");
        }

        var destination = Path.Combine(temporaryDirectory, "official-source.gpkg.zip");
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = new FileStream(
            destination,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await CopyWithLimitAsync(source, target, MaximumArchiveBytes, cancellationToken);
        return destination;
    }

    private static async Task<string> GetGeoPackagePathAsync(
        string inputPath,
        string temporaryDirectory,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("The configured GeoPackage input file does not exist.", inputPath);
        }

        var extension = Path.GetExtension(inputPath);
        if (string.Equals(extension, ".gpkg", StringComparison.OrdinalIgnoreCase))
        {
            EnsureFileSize(inputPath, MaximumGeoPackageBytes);
            return inputPath;
        }

        if (!string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Input must be a GeoPackage file or a ZIP archive containing one GeoPackage.");
        }

        using var archive = ZipFile.OpenRead(inputPath);
        var geoPackageEntries = archive.Entries
            .Where(entry => !string.IsNullOrEmpty(entry.Name) &&
                            string.Equals(Path.GetExtension(entry.Name), ".gpkg", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (geoPackageEntries.Length != 1)
        {
            throw new InvalidDataException(
                $"ZIP archive must contain exactly one GeoPackage; found {geoPackageEntries.Length}.");
        }

        var entry = geoPackageEntries[0];
        ValidateZipEntryName(entry.FullName);
        if (entry.Length is <= 0 or > MaximumGeoPackageBytes)
        {
            throw new InvalidDataException("The GeoPackage ZIP entry is empty or exceeds the configured size limit.");
        }

        var destination = Path.Combine(temporaryDirectory, "source.gpkg");
        await using var source = entry.Open();
        await using var target = new FileStream(
            destination,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var copiedBytes = await CopyWithLimitAsync(source, target, MaximumGeoPackageBytes, cancellationToken);
        if (copiedBytes != entry.Length)
        {
            throw new InvalidDataException("The extracted GeoPackage length does not match the ZIP directory entry.");
        }

        return destination;
    }

    private static void ValidateZipEntryName(string entryName)
    {
        var normalized = entryName.Replace('\\', '/');
        if (normalized.StartsWith("/", StringComparison.Ordinal) ||
            Regex.IsMatch(normalized, @"^[A-Za-z]:", RegexOptions.CultureInvariant) ||
            normalized.Split('/').Any(segment => segment is "." or ".."))
        {
            throw new InvalidDataException("ZIP entry contains a rooted or traversal path.");
        }
    }

    private static void ValidateGeoPackageSignature(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> signature = stackalloc byte[16];
        if (stream.Read(signature) != signature.Length ||
            !signature.SequenceEqual("SQLite format 3\0"u8))
        {
            throw new InvalidDataException("Input does not have a valid SQLite/GeoPackage file signature.");
        }
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void EnsureFileSize(string path, long maximumBytes)
    {
        var length = new FileInfo(path).Length;
        if (length <= 0 || length > maximumBytes)
        {
            throw new InvalidDataException("Input file is empty or exceeds the configured size limit.");
        }
    }

    private static async Task<long> CopyWithLimitAsync(
        Stream source,
        Stream destination,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long copied = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                return copied;
            }

            copied += read;
            if (copied > maximumBytes)
            {
                throw new InvalidDataException("Stream exceeds the configured size limit.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    private static IReadOnlyList<AdministrativeSourceRecord> ReadSourceRecords(
        string geoPackagePath,
        AdministrativeGeoPackageImportRequest request)
    {
        var records = new Dictionary<string, AdministrativeSourceRecord>(StringComparer.Ordinal);
        try
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = geoPackagePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString();
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var layers = ReadFeatureLayers(connection, request.LayerName);
            foreach (var layer in layers)
            {
                ReadLayerRecords(connection, layer, request, records);
            }
        }
        catch (SqliteException exception)
        {
            throw new InvalidDataException("The GeoPackage could not be read as a valid SQLite database.", exception);
        }

        if (records.Count == 0)
        {
            throw new InvalidDataException(
                $"No GeoPackage features matched {request.NamespaceField}='{request.NamespaceValue}'.");
        }

        return records.Values.OrderBy(record => record.AdminCode, StringComparer.Ordinal).ToArray();
    }

    private static List<GeoPackageLayer> ReadFeatureLayers(SqliteConnection connection, string? requestedLayer)
    {
        var layers = new List<GeoPackageLayer>();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT c.table_name, c.srs_id, g.column_name, g.srs_id
            FROM gpkg_contents c
            JOIN gpkg_geometry_columns g ON g.table_name = c.table_name
            WHERE c.data_type = 'features'
            ORDER BY c.table_name
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var tableName = reader.GetString(0);
            if (!string.IsNullOrWhiteSpace(requestedLayer) &&
                !string.Equals(tableName, requestedLayer, StringComparison.Ordinal))
            {
                continue;
            }

            if (!SqlIdentifierPattern.IsMatch(tableName) ||
                !SqlIdentifierPattern.IsMatch(reader.GetString(2)))
            {
                throw new InvalidDataException("GeoPackage layer or geometry column is not a safe SQL identifier.");
            }

            layers.Add(new GeoPackageLayer(
                tableName,
                reader.GetString(2),
                reader.IsDBNull(1) ? null : reader.GetInt32(1),
                reader.IsDBNull(3) ? null : reader.GetInt32(3)));
        }

        if (!string.IsNullOrWhiteSpace(requestedLayer) && layers.Count == 0)
        {
            throw new InvalidDataException($"GeoPackage layer '{requestedLayer}' was not found.");
        }

        return layers;
    }

    private static void ReadLayerRecords(
        SqliteConnection connection,
        GeoPackageLayer layer,
        AdministrativeGeoPackageImportRequest request,
        Dictionary<string, AdministrativeSourceRecord> records)
    {
        var columns = ReadColumnNames(connection, layer.TableName);
        var namespaceColumn = FindColumn(columns, request.NamespaceField);
        if (namespaceColumn is null)
        {
            if (!string.IsNullOrWhiteSpace(request.LayerName))
            {
                throw new InvalidDataException(
                    $"GeoPackage layer '{request.LayerName}' does not contain the required namespace field.");
            }

            return;
        }

        var codeColumn = FindColumn(columns, request.AdminCodeField);
        var nameColumn = FindColumn(columns, request.NameField);
        if (codeColumn is null || nameColumn is null)
        {
            throw new InvalidDataException(
                $"Selected layer '{layer.TableName}' must contain '{request.AdminCodeField}' and '{request.NameField}'.");
        }

        if (layer.ContentsSrsId != SourceSrid || layer.GeometrySrsId != SourceSrid)
        {
            throw new InvalidDataException(
                $"Layer '{layer.TableName}' has contents SRS {layer.ContentsSrsId} and geometry-column SRS {layer.GeometrySrsId}; expected EPSG:{SourceSrid}.");
        }

        using var command = connection.CreateCommand();
        command.CommandText =
            $"SELECT {QuoteIdentifier(codeColumn)}, {QuoteIdentifier(nameColumn)}, {QuoteIdentifier(layer.GeometryColumn)} " +
            $"FROM {QuoteIdentifier(layer.TableName)} WHERE {QuoteIdentifier(namespaceColumn)} = @namespace";
        command.Parameters.AddWithValue("@namespace", request.NamespaceValue);
        using var reader = command.ExecuteReader();
        var geometryReader = new GeoPackageGeoReader();
        while (reader.Read())
        {
            var adminCode = reader.IsDBNull(0) ? null : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)?.Trim();
            var name = reader.IsDBNull(1) ? null : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(adminCode) || string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidDataException("Selected feature has a missing admin_code or name.");
            }

            if (reader.IsDBNull(2))
            {
                throw new InvalidDataException($"Selected feature '{adminCode}' has no geometry.");
            }

            var geometry = geometryReader.Read((byte[])reader.GetValue(2));
            if (geometry is null || (geometry.SRID > 0 && geometry.SRID != SourceSrid))
            {
                throw new InvalidDataException(
                    $"Selected feature '{adminCode}' has geometry SRS {geometry?.SRID}; expected EPSG:{SourceSrid}.");
            }

            geometry.SRID = SourceSrid;
            if (!records.TryAdd(adminCode, new AdministrativeSourceRecord(adminCode, name, NormalizePolygon(geometry))))
            {
                throw new InvalidDataException($"Duplicate admin_code '{adminCode}' in the source GeoPackage.");
            }
        }
    }

    private static List<string> ReadColumnNames(SqliteConnection connection, string tableName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({QuoteIdentifier(tableName)})";
        using var reader = command.ExecuteReader();
        var columns = new List<string>();
        while (reader.Read())
        {
            columns.Add(reader.GetString(1));
        }

        return columns;
    }

    private static string? FindColumn(IEnumerable<string> columns, string requestedName) =>
        columns.FirstOrDefault(column => string.Equals(column, requestedName, StringComparison.OrdinalIgnoreCase));

    private static string QuoteIdentifier(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private sealed record GeoPackageLayer(
        string TableName,
        string GeometryColumn,
        int? ContentsSrsId,
        int? GeometrySrsId);

    private static MultiPolygon NormalizePolygon(Geometry geometry)
    {
        if (geometry.IsEmpty ||
            geometry.Coordinates.Any(coordinate =>
                !double.IsFinite(coordinate.X) || !double.IsFinite(coordinate.Y)))
        {
            throw new InvalidDataException("Selected feature geometry is empty or contains non-finite coordinates.");
        }

        if (!geometry.IsValid)
        {
            throw new InvalidDataException("Selected feature geometry is invalid.");
        }

        MultiPolygon multiPolygon = geometry switch
        {
            Polygon polygon => polygon.Factory.CreateMultiPolygon([(Polygon)polygon.Copy()]),
            MultiPolygon polygon => (MultiPolygon)polygon.Copy(),
            _ => throw new InvalidDataException(
                $"Selected feature must be Polygon or MultiPolygon, not {geometry.GeometryType}.")
        };
        multiPolygon.SRID = SourceSrid;
        multiPolygon.Normalize();
        return multiPolygon;
    }

    private async Task<IReadOnlyList<AdministrativeSourceRecord>> TransformRecordsAsync(
        IReadOnlyList<AdministrativeSourceRecord> sourceRecords,
        CancellationToken cancellationToken)
    {
        var transformed = new List<AdministrativeSourceRecord>(sourceRecords.Count);
        var connection = dbContext.Database.GetDbConnection();
        var shouldCloseConnection = connection.State != ConnectionState.Open;
        if (shouldCloseConnection)
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            foreach (var sourceRecord in sourceRecords)
            {
                var wkb = new WKBWriter().Write(sourceRecord.Geometry);
                await using var command = connection.CreateCommand();
                command.CommandText =
                    "SELECT ST_AsBinary(ST_Transform(ST_GeomFromWKB(@sourceWkb, 23700), 4326))";
                var parameter = command.CreateParameter();
                parameter.ParameterName = "sourceWkb";
                parameter.DbType = DbType.Binary;
                parameter.Value = wkb;
                command.Parameters.Add(parameter);

                var result = await command.ExecuteScalarAsync(cancellationToken);
                if (result is not byte[] transformedWkb)
                {
                    throw new InvalidDataException(
                        $"PostGIS returned no transformed geometry for admin_code '{sourceRecord.AdminCode}'.");
                }

                var geometry = new WKBReader().Read(transformedWkb);
                geometry.SRID = TargetSrid;
                var normalized = NormalizePolygon(geometry);
                normalized.SRID = TargetSrid;
                if (normalized.Coordinates.Any(coordinate =>
                        coordinate.X is < -180 or > 180 || coordinate.Y is < -90 or > 90))
                {
                    throw new InvalidDataException(
                        $"Transformed geometry for admin_code '{sourceRecord.AdminCode}' is outside EPSG:4326 bounds.");
                }

                transformed.Add(sourceRecord with { Geometry = normalized });
            }
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }

        return transformed;
    }

    private async Task<AdministrativeGeoPackageImportResult> PersistImportAsync(
        AdministrativeGeoPackageImportRequest request,
        string sourceSha256,
        IReadOnlyList<AdministrativeSourceRecord> records,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        try
        {
            await UpsertDataSourceAsync(request, cancellationToken);
            var adminCodes = records.Select(record => record.AdminCode).ToArray();
            var existingCounties = await dbContext.Counties
                .Where(county => adminCodes.Contains(county.AdminCode))
                .ToDictionaryAsync(county => county.AdminCode, StringComparer.Ordinal, cancellationToken);
            var importedAt = clock.UtcNow;
            var insertCount = 0;
            var updateCount = 0;
            var unchangedCount = 0;

            foreach (var record in records)
            {
                if (!existingCounties.TryGetValue(record.AdminCode, out var county))
                {
                    dbContext.Counties.Add(new County
                    {
                        Id = CreateStableCountyId(record.AdminCode),
                        Name = record.Name,
                        AdminCode = record.AdminCode,
                        Geometry = record.Geometry,
                        SourceName = request.DatasetName,
                        LicenseRef = request.LicenseName,
                        SourceVersion = request.CountySourceVersion,
                        UpdatedAt = importedAt
                    });
                    insertCount++;
                    continue;
                }

                var changed = !string.Equals(county.Name, record.Name, StringComparison.Ordinal) ||
                              !county.Geometry.EqualsExact(record.Geometry) ||
                              !string.Equals(county.SourceName, request.DatasetName, StringComparison.Ordinal) ||
                              !string.Equals(county.LicenseRef, request.LicenseName, StringComparison.Ordinal) ||
                              !string.Equals(county.SourceVersion, request.CountySourceVersion, StringComparison.Ordinal);
                if (!changed)
                {
                    unchangedCount++;
                    continue;
                }

                county.Name = record.Name;
                county.Geometry = record.Geometry;
                county.SourceName = request.DatasetName;
                county.LicenseRef = request.LicenseName;
                county.SourceVersion = request.CountySourceVersion;
                county.UpdatedAt = importedAt;
                updateCount++;
            }

            dbContext.AdministrativeImportRuns.Add(new AdministrativeImportRun
            {
                Id = Guid.NewGuid(),
                DataSourceId = request.SourceId,
                SourceUrl = request.SourceUrl,
                DatasetName = request.DatasetName,
                LicenseName = request.LicenseName,
                LicenseUrl = request.LicenseUrl,
                SourceSha256 = sourceSha256,
                ImporterVersion = ImporterVersion,
                ImportedAt = importedAt,
                SourceCrs = $"EPSG:{SourceSrid}",
                TargetCrs = $"EPSG:{TargetSrid}",
                NamespaceFilter = $"{request.NamespaceField}='{request.NamespaceValue}'",
                GeometryOperations =
                    $"{GeometryOperations} from EPSG:{SourceSrid} to EPSG:{TargetSrid}; filter {request.NamespaceField}='{request.NamespaceValue}'",
                InsertCount = insertCount,
                UpdateCount = updateCount,
                UnchangedCount = unchangedCount,
                DeleteCount = 0
            });

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new AdministrativeGeoPackageImportResult(
                sourceSha256,
                records.Count,
                insertCount,
                updateCount,
                unchangedCount,
                0,
                importedAt);
        }
        catch (Exception importException)
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackException)
            {
                throw new AggregateException(
                    "Administrative import failed and the database transaction rollback also failed.",
                    importException,
                    rollbackException);
            }

            throw;
        }
    }

    private async Task UpsertDataSourceAsync(
        AdministrativeGeoPackageImportRequest request,
        CancellationToken cancellationToken)
    {
        var source = await dbContext.DataSources.SingleOrDefaultAsync(
            item => item.Id == request.SourceId,
            cancellationToken);
        if (source is null)
        {
            dbContext.DataSources.Add(new DataSource
            {
                Id = request.SourceId,
                Name = request.DatasetName,
                OriginUrl = request.SourceUrl,
                AdapterType = "administrative-geopackage",
                AccessMethod = request.DownloadOfficialSource ? "approved-direct-download" : "local-file",
                ApprovalStatus = request.OwnerAuthorized ? "approved" : "draft",
                LegalBasis = request.LicenseName,
                LicenseUrl = request.LicenseUrl,
                Attribution = $"{request.Owner} — {request.DatasetName}, {request.LicenseName}",
                RequestBudget = 0,
                MonthlyCostCap = 0,
                Enabled = false,
                Owner = request.Owner
            });
            return;
        }

        if (!string.Equals(source.OriginUrl, request.SourceUrl, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Data source ID '{request.SourceId}' is already registered for a different URL.");
        }

        source.Name = request.DatasetName;
        source.AdapterType = "administrative-geopackage";
        source.AccessMethod = request.DownloadOfficialSource ? "approved-direct-download" : "local-file";
        source.ApprovalStatus = request.OwnerAuthorized ? "approved" : "draft";
        source.LegalBasis = request.LicenseName;
        source.LicenseUrl = request.LicenseUrl;
        source.Attribution = $"{request.Owner} — {request.DatasetName}, {request.LicenseName}";
        source.Enabled = false;
        source.Owner = request.Owner;
    }

    private static string CreateStableCountyId(string adminCode)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(adminCode));
        return Convert.ToHexString(digest.AsSpan(0, 16)).ToLowerInvariant();
    }

    private sealed record AdministrativeSourceRecord(string AdminCode, string Name, MultiPolygon Geometry);
}
