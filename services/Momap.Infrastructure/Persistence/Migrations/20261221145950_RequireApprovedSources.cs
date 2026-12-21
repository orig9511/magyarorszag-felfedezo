using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Momap.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RequireApprovedSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_data_sources_approval_required",
                table: "data_sources",
                sql: "NOT enabled OR approval_status = 'approved'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException(
                "Destructive schema rollback is disabled. Apply a forward corrective migration after review.");
        }
    }
}
