using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// When an agency asked for another look at its suspended project, and the notices about decisions on
/// projects (ADR-0192).
/// </summary>
public partial class ProjectNotices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "review_requested_at",
            schema: "market",
            table: "off_plan_projects",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 17");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_review_request",
            schema: "market",
            table: "off_plan_projects",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 20");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_review_request",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropColumn(
            name: "review_requested_at",
            schema: "market",
            table: "off_plan_projects");

        // Neither is known before this migration.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 14;");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 19;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 14");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 19");
    }
}
