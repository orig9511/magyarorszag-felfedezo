using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Momap.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase05QualityPublication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_snapshot_versions_state",
                table: "snapshot_versions");

            migrationBuilder.DropIndex(
                name: "IX_event_sources_event_id",
                table: "event_sources");

            migrationBuilder.CreateIndex(
                name: "ux_snapshot_versions_single_published",
                table: "snapshot_versions",
                column: "state",
                unique: true,
                filter: "state = 'published'");

            migrationBuilder.CreateIndex(
                name: "ux_review_queue_open_entity",
                table: "review_queue",
                columns: new[] { "entity_kind", "entity_id" },
                unique: true,
                filter: "decided_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_canonical_status",
                table: "events",
                sql: "canonical_status IN ('active', 'cancelled', 'postponed', 'expired', 'quarantined')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_moderation_status",
                table: "events",
                sql: "moderation_status IN ('pending', 'approved', 'rejected', 'quarantined')");

            migrationBuilder.CreateIndex(
                name: "ux_event_sources_event_source",
                table: "event_sources",
                columns: new[] { "event_id", "source_id" },
                unique: true,
                filter: "occurrence_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_event_sources_event_source_occurrence",
                table: "event_sources",
                columns: new[] { "event_id", "source_id", "occurrence_id" },
                unique: true,
                filter: "occurrence_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_occurrences_status",
                table: "event_occurrences",
                sql: "status IN ('scheduled', 'cancelled', 'postponed', 'expired', 'invalid')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_snapshot_versions_single_published",
                table: "snapshot_versions");

            migrationBuilder.DropIndex(
                name: "ux_review_queue_open_entity",
                table: "review_queue");

            migrationBuilder.DropCheckConstraint(
                name: "ck_events_canonical_status",
                table: "events");

            migrationBuilder.DropCheckConstraint(
                name: "ck_events_moderation_status",
                table: "events");

            migrationBuilder.DropIndex(
                name: "ux_event_sources_event_source",
                table: "event_sources");

            migrationBuilder.DropIndex(
                name: "ux_event_sources_event_source_occurrence",
                table: "event_sources");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_occurrences_status",
                table: "event_occurrences");

            migrationBuilder.CreateIndex(
                name: "ix_snapshot_versions_state",
                table: "snapshot_versions",
                column: "state");

            migrationBuilder.CreateIndex(
                name: "IX_event_sources_event_id",
                table: "event_sources",
                column: "event_id");
        }
    }
}
