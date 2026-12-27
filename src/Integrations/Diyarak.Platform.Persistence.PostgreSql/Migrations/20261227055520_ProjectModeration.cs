using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Visitors' reports on off-plan projects, why moderators took a project down, and the actions of the
/// moderation log for both (ADR-0191).
/// </summary>
public partial class ProjectModeration : Migration
{
    private static readonly string[] ProjectIdCreatedAt = ["project_id", "created_at"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddColumn<string>(
            name: "suspension_reason",
            schema: "market",
            table: "off_plan_projects",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "project_reports",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<int>(type: "integer", nullable: false),
                comment = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_project_reports", x => x.id);
                table.CheckConstraint("ck_market_project_reports_comment_length", "comment IS NULL OR char_length(comment) <= 500");
                table.CheckConstraint("ck_market_project_reports_reason", "reason BETWEEN 1 AND 5");
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_suspension",
            schema: "market",
            table: "off_plan_projects",
            sql: "suspension_reason IS NULL OR (NOT is_published AND char_length(suspension_reason) BETWEEN 1 AND 500)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 19");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 6");

        migrationBuilder.CreateIndex(
            name: "ix_market_project_reports_project_id_created_at",
            schema: "market",
            table: "project_reports",
            columns: ProjectIdCreatedAt);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "project_reports",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_suspension",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropColumn(
            name: "suspension_reason",
            schema: "market",
            table: "off_plan_projects");

        // Decisions about projects are not known before this migration.
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 16 OR subject_type > 5;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 16");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 5");
    }
}
