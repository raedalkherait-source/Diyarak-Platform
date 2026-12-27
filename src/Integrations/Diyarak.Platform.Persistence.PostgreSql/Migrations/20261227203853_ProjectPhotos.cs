using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Photos of off-plan projects, in a table of their own (ADR-0209).</summary>
public partial class ProjectPhotos : Migration
{
    private static readonly string[] ProjectAndPosition = ["project_id", "position"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_changes",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_changes",
            schema: "market",
            table: "contractors");

        migrationBuilder.CreateTable(
            name: "project_photos",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                storage_key = table.Column<string>(type: "text", nullable: false),
                format = table.Column<int>(type: "integer", nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_project_photos", x => x.id);
                table.CheckConstraint("ck_market_project_photos_position_range", "position >= 0 AND position < 60");
                table.CheckConstraint("ck_market_project_photos_size_range", "size_bytes > 0 AND size_bytes <= 10485760");
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_changes",
            schema: "market",
            table: "off_plan_projects",
            sql: "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 31 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_changes",
            schema: "market",
            table: "contractors",
            sql: "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 31 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");

        migrationBuilder.CreateIndex(
            name: "ux_market_project_photos_project_id_position",
            schema: "market",
            table: "project_photos",
            columns: ProjectAndPosition,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_market_project_photos_storage_key",
            schema: "market",
            table: "project_photos",
            column: "storage_key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // New photos are a change that the older version does not know.
        migrationBuilder.Sql(
            """
            UPDATE market.off_plan_projects SET changed_what = NULL, previous_name = NULL, changed_first_at = NULL, changed_last_at = NULL WHERE changed_what = 16;
            UPDATE market.off_plan_projects SET changed_what = changed_what - 16 WHERE changed_what > 16;
            """);

        migrationBuilder.DropTable(
            name: "project_photos",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_changes",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_changes",
            schema: "market",
            table: "contractors");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_changes",
            schema: "market",
            table: "off_plan_projects",
            sql: "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 15 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_changes",
            schema: "market",
            table: "contractors",
            sql: "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 15 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");
    }
}
