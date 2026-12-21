using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Momap.Application.Abstractions;
using Momap.Infrastructure.GeospatialImport;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace Momap.IntegrationTests;

[Collection("PostGIS")]
public sealed class AdministrativeGeoPackageImporterTests(PostgisDatabaseFixture fixture)
{
    [Fact]
    public async Task Synthetic_zip_import_filters_transforms_and_is_idempotent()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context);
        var archivePath = await source.CreateZipAsync();
        var request = source.CreateRequest(inputPath: archivePath, expectedSha256: await HashFileAsync(archivePath));
        var clock = new TestClock(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        var importer = new AdministrativeGeoPackageImporter(
            context,
            clock,
            NullLogger<AdministrativeGeoPackageImporter>.Instance);

        var firstRun = await importer.ImportAsync(request);
        Assert.Equal(20, firstRun.ProcessedCount);
        Assert.Equal(20, firstRun.InsertCount);
        Assert.Equal(0, firstRun.UpdateCount);
        Assert.Equal(0, firstRun.UnchangedCount);
        Assert.Equal(0, firstRun.DeleteCount);

        context.ChangeTracker.Clear();
        var countiesBefore = await context.Counties.AsNoTracking()
            .Where(county => source.AdminCodes.Contains(county.AdminCode))
            .OrderBy(county => county.AdminCode)
            .ToListAsync();
        Assert.Equal(20, countiesBefore.Count);
        Assert.Equal(20, countiesBefore.Select(county => county.AdminCode).Distinct().Count());
        Assert.All(countiesBefore, county =>
        {
            Assert.True(county.Geometry.IsValid);
            Assert.Equal(4326, county.Geometry.SRID);
        });

        var projectedCounty = countiesBefore.Single(county => county.AdminCode == source.AdminCodes[0]);
        var expectedCenter = source.ExpectedCenters[source.AdminCodes[0]];
        Assert.True(projectedCounty.Geometry.Contains(
            GeometryFactory.CreatePoint(expectedCenter)));
        Assert.False(await context.Counties.AsNoTracking().AnyAsync(
            county => county.AdminCode == source.ExcludedAdminCode));
        Assert.False(await context.Counties.AsNoTracking().AnyAsync(
            county => source.AdminCodes.Contains(county.AdminCode) &&
                      county.Geometry.Contains(GeometryFactory.CreatePoint(new Coordinate(-125, 35)))));

        var identitiesBefore = countiesBefore.ToDictionary(county => county.AdminCode, county => county.Id);
        var geometriesBefore = countiesBefore.ToDictionary(
            county => county.AdminCode,
            county => new WKBWriter().Write(county.Geometry));
        var timestampsBefore = countiesBefore.ToDictionary(county => county.AdminCode, county => county.UpdatedAt);

        clock.UtcNow = clock.UtcNow.AddHours(1);
        var secondRun = await importer.ImportAsync(request);
        Assert.Equal(20, secondRun.ProcessedCount);
        Assert.Equal(0, secondRun.InsertCount);
        Assert.Equal(0, secondRun.UpdateCount);
        Assert.Equal(20, secondRun.UnchangedCount);
        Assert.Equal(0, secondRun.DeleteCount);

        context.ChangeTracker.Clear();
        var countiesAfter = await context.Counties.AsNoTracking()
            .Where(county => source.AdminCodes.Contains(county.AdminCode))
            .OrderBy(county => county.AdminCode)
            .ToListAsync();
        Assert.Equal(identitiesBefore, countiesAfter.ToDictionary(county => county.AdminCode, county => county.Id));
        Assert.Equal(
            timestampsBefore,
            countiesAfter.ToDictionary(county => county.AdminCode, county => county.UpdatedAt));
        foreach (var county in countiesAfter)
        {
            Assert.Equal(geometriesBefore[county.AdminCode], new WKBWriter().Write(county.Geometry));
        }

        var runHistory = await context.AdministrativeImportRuns.AsNoTracking()
            .Where(run => run.DataSourceId == request.SourceId)
            .OrderBy(run => run.ImportedAt)
            .ToListAsync();
        Assert.Equal(2, runHistory.Count);
        Assert.All(runHistory, run =>
        {
            Assert.Equal(source.SourceUrl, run.SourceUrl);
            Assert.Equal("Synthetic test data", run.LicenseName);
            Assert.Equal("EPSG:23700", run.SourceCrs);
            Assert.Equal("EPSG:4326", run.TargetCrs);
            Assert.Equal("namespace='HU.AU.CY'", run.NamespaceFilter);
        });
    }

    [Fact]
    public async Task Changed_feature_updates_county_without_replacing_its_id()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var original = await SyntheticGeoPackage.CreateAsync(context);
        var clock = new TestClock(new DateTimeOffset(2026, 12, 21, 13, 0, 0, TimeSpan.Zero));
        var importer = new AdministrativeGeoPackageImporter(
            context,
            clock,
            NullLogger<AdministrativeGeoPackageImporter>.Instance);
        var originalRequest = original.CreateRequest(
            inputPath: original.Path,
            expectedSha256: await HashFileAsync(original.Path));
        await importer.ImportAsync(originalRequest);

        context.ChangeTracker.Clear();
        var originalCounty = await context.Counties.AsNoTracking()
            .SingleAsync(county => county.AdminCode == original.AdminCodes[0]);
        var updatedAt = originalCounty.UpdatedAt;
        var id = originalCounty.Id;

        clock.UtcNow = clock.UtcNow.AddHours(1);
        await using var changed = await SyntheticGeoPackage.CreateAsync(
            context,
            adminCodePrefix: original.AdminCodePrefix,
            sourceId: original.SourceId,
            firstName: "Synthetic updated name");
        var changedRequest = changed.CreateRequest(
            inputPath: changed.Path,
            expectedSha256: await HashFileAsync(changed.Path));

        var result = await importer.ImportAsync(changedRequest);
        Assert.Equal(0, result.InsertCount);
        Assert.Equal(1, result.UpdateCount);
        Assert.Equal(19, result.UnchangedCount);
        Assert.Equal(0, result.DeleteCount);

        context.ChangeTracker.Clear();
        var changedCounty = await context.Counties.AsNoTracking()
            .SingleAsync(county => county.AdminCode == original.AdminCodes[0]);
        Assert.Equal(id, changedCounty.Id);
        Assert.Equal("Synthetic updated name", changedCounty.Name);
        Assert.True(changedCounty.UpdatedAt > updatedAt);
    }

    [Fact]
    public async Task Invalid_checksum_is_rejected_before_database_changes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context);
        var request = source.CreateRequest(inputPath: source.Path, expectedSha256: new string('0', 64));
        var importer = CreateImporter(context);

        await Assert.ThrowsAsync<InvalidDataException>(() => importer.ImportAsync(request));
        Assert.False(await context.Counties.AnyAsync(county => source.AdminCodes.Contains(county.AdminCode)));
        Assert.False(await context.DataSources.AnyAsync(sourceEntity => sourceEntity.Id == request.SourceId));
        Assert.False(await context.AdministrativeImportRuns.AnyAsync(run => run.DataSourceId == request.SourceId));
    }

    [Fact]
    public async Task Corrupt_geopackage_is_rejected_without_database_changes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context);
        var corruptPath = Path.Combine(source.DirectoryPath, "corrupt.gpkg");
        await File.WriteAllTextAsync(corruptPath, "not a GeoPackage");
        var request = source.CreateRequest(inputPath: corruptPath, expectedSha256: await HashFileAsync(corruptPath));

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateImporter(context).ImportAsync(request));
        Assert.False(await context.Counties.AnyAsync(county => source.AdminCodes.Contains(county.AdminCode)));
        Assert.False(await context.DataSources.AnyAsync(sourceEntity => sourceEntity.Id == request.SourceId));
    }

    [Fact]
    public async Task Missing_admin_code_is_rejected_without_database_changes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context, omitAdminCode: true);
        var request = source.CreateRequest(inputPath: source.Path, expectedSha256: await HashFileAsync(source.Path));

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateImporter(context).ImportAsync(request));
        Assert.False(await context.Counties.AnyAsync(county => county.AdminCode.StartsWith(source.AdminCodePrefix)));
    }

    [Fact]
    public async Task Invalid_geometry_is_rejected_without_database_changes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context, invalidFirstGeometry: true);
        var request = source.CreateRequest(inputPath: source.Path, expectedSha256: await HashFileAsync(source.Path));

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateImporter(context).ImportAsync(request));
        Assert.False(await context.Counties.AnyAsync(county => source.AdminCodes.Contains(county.AdminCode)));
    }

    [Fact]
    public async Task Failed_import_history_write_rolls_back_county_and_source_changes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context);
        var request = source.CreateRequest(
            inputPath: source.Path,
            expectedSha256: await HashFileAsync(source.Path),
            datasetName: "Synthetic transaction rollback fixture");
        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE administrative_import_runs
            ADD CONSTRAINT ck_test_administrative_import_rollback
            CHECK (dataset_name <> 'Synthetic transaction rollback fixture')
            """);

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => CreateImporter(context).ImportAsync(request));
            await using var verificationContext = new MomapDbContext(fixture.Options);
            Assert.False(await verificationContext.Counties.AsNoTracking()
                .AnyAsync(county => source.AdminCodes.Contains(county.AdminCode)));
            Assert.False(await verificationContext.DataSources.AsNoTracking()
                .AnyAsync(sourceEntity => sourceEntity.Id == request.SourceId));
            Assert.False(await verificationContext.AdministrativeImportRuns.AsNoTracking()
                .AnyAsync(run => run.DataSourceId == request.SourceId));
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                "ALTER TABLE administrative_import_runs DROP CONSTRAINT IF EXISTS ck_test_administrative_import_rollback");
        }
    }

    [Fact]
    public async Task Zip_path_traversal_is_rejected_without_database_changes()
    {
        await using var context = new MomapDbContext(fixture.Options);
        await using var source = await SyntheticGeoPackage.CreateAsync(context);
        var archivePath = Path.Combine(source.DirectoryPath, "traversal.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../synthetic.gpkg");
            await using var entryStream = entry.Open();
            await using var input = File.OpenRead(source.Path);
            await input.CopyToAsync(entryStream);
        }

        var request = source.CreateRequest(inputPath: archivePath, expectedSha256: await HashFileAsync(archivePath));
        await Assert.ThrowsAsync<InvalidDataException>(() => CreateImporter(context).ImportAsync(request));
        Assert.False(await context.Counties.AnyAsync(county => source.AdminCodes.Contains(county.AdminCode)));
    }

    private static AdministrativeGeoPackageImporter CreateImporter(MomapDbContext context) =>
        new(context, new TestClock(DateTimeOffset.UtcNow), NullLogger<AdministrativeGeoPackageImporter>.Instance);

    private static GeometryFactory GeometryFactory =>
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    private static async Task<string> HashFileAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed class TestClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
    }

    private sealed class SyntheticGeoPackage : IAsyncDisposable
    {
        private readonly MomapDbContext _context;

        private SyntheticGeoPackage(
            MomapDbContext context,
            string directoryPath,
            string adminCodePrefix,
            Guid sourceId)
        {
            _context = context;
            DirectoryPath = directoryPath;
            Path = System.IO.Path.Combine(directoryPath, "synthetic-admin-units.gpkg");
            AdminCodePrefix = adminCodePrefix;
            SourceId = sourceId;
            AdminCodes = Enumerable.Range(1, 20)
                .Select(index => $"{adminCodePrefix}-{index:00}")
                .ToArray();
            ExcludedAdminCode = $"{adminCodePrefix}-EXCLUDED";
            ExpectedCenters = new Dictionary<string, Coordinate>(StringComparer.Ordinal);
        }

        public string DirectoryPath { get; }
        public string Path { get; }
        public string AdminCodePrefix { get; }
        public Guid SourceId { get; }
        public IReadOnlyList<string> AdminCodes { get; }
        public string ExcludedAdminCode { get; }
        public Dictionary<string, Coordinate> ExpectedCenters { get; }
        public string SourceUrl => "https://example.invalid/synthetic-admin-units.gpkg.zip";

        public static async Task<SyntheticGeoPackage> CreateAsync(
            MomapDbContext context,
            string? adminCodePrefix = null,
            Guid? sourceId = null,
            string? firstName = null,
            bool omitAdminCode = false,
            bool invalidFirstGeometry = false)
        {
            var prefix = adminCodePrefix ?? $"SYNTH-{Guid.NewGuid():N}";
            var test = new SyntheticGeoPackage(
                context,
                System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"momap-synthetic-gpkg-{Guid.NewGuid():N}"),
                prefix,
                sourceId ?? Guid.NewGuid());
            Directory.CreateDirectory(test.DirectoryPath);

            var srtext = await ReadSourceCoordinateSystemAsync(context);
            var features = new List<SyntheticFeature>();
            for (var index = 1; index <= 20; index++)
            {
                var adminCode = test.AdminCodes[index - 1];
                var minX = 18.0 + (index * 0.04);
                var minY = 46.0 + (index * 0.03);
                Geometry targetGeometry = CreateTargetGeometry(minX, minY, invalidFirstGeometry && index == 1);
                var sourceGeometry = await ProjectToSourceCrsAsync(context, targetGeometry);
                sourceGeometry.SRID = 23700;

                features.Add(new SyntheticFeature(
                    index,
                    "HU.AU.CY",
                    adminCode,
                    index == 1 && firstName is not null ? firstName : $"Synthetic test area {index:00}",
                    sourceGeometry));
                test.ExpectedCenters.Add(adminCode, new Coordinate(minX + 0.01, minY + 0.01));
            }

            var excludedTarget = CreateTargetGeometry(20.0, 47.0, invalid: false);
            var excludedGeometry = await ProjectToSourceCrsAsync(context, excludedTarget);
            excludedGeometry.SRID = 23700;
            features.Add(new SyntheticFeature(
                21,
                "HU.AU.PR",
                test.ExcludedAdminCode,
                "Synthetic excluded administrative unit",
                excludedGeometry));

            WriteGeoPackage(test.Path, srtext, features, omitAdminCode);
            return test;
        }

        public AdministrativeGeoPackageImportRequest CreateRequest(
            string inputPath,
            string expectedSha256,
            string datasetName = "Synthetic GeoPackage fixture (tests only)") =>
            new()
            {
                InputPath = inputPath,
                ExpectedSha256 = expectedSha256,
                SourceId = SourceId,
                SourceUrl = SourceUrl,
                DatasetName = datasetName,
                LicenseName = "Synthetic test data",
                LicenseUrl = "https://example.invalid/synthetic-license",
                Owner = "Automated tests",
                OwnerAuthorized = false,
                CountySourceVersion = "fixture",
                ExpectedFeatureCount = 20
            };

        public async Task<string> CreateZipAsync()
        {
            var zipPath = System.IO.Path.Combine(DirectoryPath, "synthetic-admin-units.zip");
            using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                archive.CreateEntryFromFile(Path, "nested/synthetic-admin-units.gpkg");
            }

            await Task.CompletedTask;
            return zipPath;
        }

        public async ValueTask DisposeAsync()
        {
            _context.ChangeTracker.Clear();
            await _context.AdministrativeImportRuns
                .Where(run => run.DataSourceId == SourceId)
                .ExecuteDeleteAsync();
            await _context.Counties
                .Where(county => AdminCodes.Contains(county.AdminCode))
                .ExecuteDeleteAsync();
            await _context.DataSources
                .Where(source => source.Id == SourceId)
                .ExecuteDeleteAsync();
            Directory.Delete(DirectoryPath, recursive: true);
        }

        private sealed record SyntheticFeature(int Fid, string Namespace, string Code, string Name, Geometry Geometry);

        private static void WriteGeoPackage(
            string path,
            string srtext,
            IReadOnlyList<SyntheticFeature> features,
            bool omitAdminCode)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            using (var create = connection.CreateCommand())
            {
                create.CommandText =
                    $"""
                    PRAGMA application_id = 1196444487;
                    CREATE TABLE gpkg_spatial_ref_sys (
                        srs_name TEXT NOT NULL, srs_id INTEGER PRIMARY KEY, organization TEXT NOT NULL,
                        organization_coordsys_id INTEGER NOT NULL, definition TEXT NOT NULL, description TEXT);
                    CREATE TABLE gpkg_contents (
                        table_name TEXT PRIMARY KEY, data_type TEXT NOT NULL, identifier TEXT, description TEXT,
                        srs_id INTEGER);
                    CREATE TABLE gpkg_geometry_columns (
                        table_name TEXT NOT NULL, column_name TEXT NOT NULL, geometry_type_name TEXT NOT NULL,
                        srs_id INTEGER NOT NULL, z TINYINT NOT NULL, m TINYINT NOT NULL);
                    CREATE TABLE admin_units (
                        fid INTEGER PRIMARY KEY AUTOINCREMENT, geom BLOB, namespace TEXT,
                        {(omitAdminCode ? string.Empty : "shn TEXT,")} namn TEXT);
                    INSERT INTO gpkg_contents VALUES ('admin_units', 'features', 'admin_units', 'Synthetic test data', 23700);
                    INSERT INTO gpkg_geometry_columns VALUES ('admin_units', 'geom', 'MULTIPOLYGON', 23700, 0, 0);
                    """;
                create.ExecuteNonQuery();
            }

            using (var srs = connection.CreateCommand())
            {
                srs.CommandText =
                    "INSERT INTO gpkg_spatial_ref_sys VALUES ('EPSG:23700', 23700, 'EPSG', 23700, @definition, 'Synthetic test CRS metadata.')";
                srs.Parameters.AddWithValue("@definition", srtext);
                srs.ExecuteNonQuery();
            }

            var geometryWriter = new GeoPackageGeoWriter();
            foreach (var feature in features)
            {
                using var insert = connection.CreateCommand();
                insert.CommandText = omitAdminCode
                    ? "INSERT INTO admin_units (fid, geom, namespace, namn) VALUES (@fid, @geom, @namespace, @name)"
                    : "INSERT INTO admin_units (fid, geom, namespace, shn, namn) VALUES (@fid, @geom, @namespace, @code, @name)";
                insert.Parameters.AddWithValue("@fid", feature.Fid);
                insert.Parameters.AddWithValue("@geom", geometryWriter.Write(feature.Geometry));
                insert.Parameters.AddWithValue("@namespace", feature.Namespace);
                if (!omitAdminCode)
                {
                    insert.Parameters.AddWithValue("@code", feature.Code);
                }

                insert.Parameters.AddWithValue("@name", feature.Name);
                insert.ExecuteNonQuery();
            }
        }

        private static Geometry CreateTargetGeometry(double minX, double minY, bool invalid)
        {
            var factory = GeometryFactory;
            var coordinates = invalid
                ? new[]
                {
                    new Coordinate(minX, minY),
                    new Coordinate(minX + 0.02, minY + 0.02),
                    new Coordinate(minX, minY + 0.02),
                    new Coordinate(minX + 0.02, minY),
                    new Coordinate(minX, minY)
                }
                : new[]
                {
                    new Coordinate(minX, minY),
                    new Coordinate(minX + 0.02, minY),
                    new Coordinate(minX + 0.02, minY + 0.02),
                    new Coordinate(minX, minY + 0.02),
                    new Coordinate(minX, minY)
                };
            var polygon = factory.CreatePolygon(coordinates);
            return invalid ? polygon : factory.CreateMultiPolygon([polygon]);
        }

        private static async Task<string> ReadSourceCoordinateSystemAsync(MomapDbContext context)
        {
            await context.Database.OpenConnectionAsync();
            try
            {
                await using var command = context.Database.GetDbConnection().CreateCommand();
                command.CommandText = "SELECT srtext FROM spatial_ref_sys WHERE srid = 23700";
                var result = await command.ExecuteScalarAsync();
                return result as string ??
                    throw new InvalidOperationException("PostGIS does not provide EPSG:23700 metadata.");
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }

        private static async Task<Geometry> ProjectToSourceCrsAsync(MomapDbContext context, Geometry targetGeometry)
        {
            await context.Database.OpenConnectionAsync();
            try
            {
                await using var command = context.Database.GetDbConnection().CreateCommand();
                command.CommandText =
                    "SELECT ST_AsBinary(ST_Transform(ST_GeomFromText(@targetWkt, 4326), 23700))";
                var parameter = command.CreateParameter();
                parameter.ParameterName = "targetWkt";
                parameter.Value = new WKTWriter().Write(targetGeometry);
                command.Parameters.Add(parameter);
                var result = await command.ExecuteScalarAsync();
                if (result is not byte[] wkb)
                {
                    throw new InvalidOperationException("PostGIS did not project the synthetic geometry.");
                }

                var geometry = new WKBReader().Read(wkb);
                geometry.SRID = 23700;
                return geometry;
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }
}
