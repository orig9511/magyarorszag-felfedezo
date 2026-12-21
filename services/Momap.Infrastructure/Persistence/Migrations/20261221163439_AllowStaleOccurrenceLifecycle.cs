using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Momap.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowStaleOccurrenceLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_event_occurrences_status",
                table: "event_occurrences");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_occurrences_status",
                table: "event_occurrences",
                sql: "status IN ('scheduled', 'cancelled', 'postponed', 'expired', 'invalid', 'stale')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_event_occurrences_status",
                table: "event_occurrences");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_occurrences_status",
                table: "event_occurrences",
                sql: "status IN ('scheduled', 'cancelled', 'postponed', 'expired', 'invalid')");
        }
    }
}
