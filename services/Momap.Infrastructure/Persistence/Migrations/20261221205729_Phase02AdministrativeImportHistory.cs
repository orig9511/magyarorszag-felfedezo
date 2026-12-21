using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Momap.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase02AdministrativeImportHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "counties",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.CreateTable(
                name: "administrative_import_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    data_source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_url = table.Column<string>(type: "text", nullable: false),
                    dataset_name = table.Column<string>(type: "text", nullable: false),
                    license_name = table.Column<string>(type: "text", nullable: false),
                    license_url = table.Column<string>(type: "text", nullable: false),
                    source_sha256 = table.Column<string>(type: "text", nullable: false),
                    importer_version = table.Column<string>(type: "text", nullable: false),
                    imported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    source_crs = table.Column<string>(type: "text", nullable: false),
                    target_crs = table.Column<string>(type: "text", nullable: false),
                    namespace_filter = table.Column<string>(type: "text", nullable: false),
                    geometry_operations = table.Column<string>(type: "text", nullable: false),
                    insert_count = table.Column<int>(type: "integer", nullable: false),
                    update_count = table.Column<int>(type: "integer", nullable: false),
                    unchanged_count = table.Column<int>(type: "integer", nullable: false),
                    delete_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_administrative_import_runs", x => x.id);
                    table.CheckConstraint("ck_administrative_import_runs_counts", "insert_count >= 0 AND update_count >= 0 AND unchanged_count >= 0 AND delete_count >= 0");
                    table.CheckConstraint("ck_administrative_import_runs_sha256", "source_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_administrative_import_runs_data_sources_data_source_id",
                        column: x => x.data_source_id,
                        principalTable: "data_sources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_administrative_import_runs_sha256",
                table: "administrative_import_runs",
                column: "source_sha256");

            migrationBuilder.CreateIndex(
                name: "ix_administrative_import_runs_source_imported",
                table: "administrative_import_runs",
                columns: new[] { "data_source_id", "imported_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "administrative_import_runs");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "counties");
        }
    }
}
