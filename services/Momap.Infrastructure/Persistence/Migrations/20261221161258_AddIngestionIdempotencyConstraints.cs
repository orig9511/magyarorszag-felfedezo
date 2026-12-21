using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Momap.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIngestionIdempotencyConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "idempotency_key",
                table: "scrape_runs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_staging_records_pending_fingerprint",
                table: "staging_records",
                column: "fingerprint",
                unique: true,
                filter: "status = 'pending'");

            migrationBuilder.CreateIndex(
                name: "ux_scrape_runs_source_idempotency",
                table: "scrape_runs",
                columns: new[] { "source_id", "idempotency_key" },
                unique: true,
                filter: "idempotency_key IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_staging_records_pending_fingerprint",
                table: "staging_records");

            migrationBuilder.DropIndex(
                name: "ux_scrape_runs_source_idempotency",
                table: "scrape_runs");

            migrationBuilder.DropColumn(
                name: "idempotency_key",
                table: "scrape_runs");
        }
    }
}
