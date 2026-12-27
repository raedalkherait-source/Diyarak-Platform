using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Drafts of off-plan projects can wait for moderators before their first publication (ADR-0193).
/// </summary>
public partial class ProjectReview : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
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

        migrationBuilder.AddColumn<string>(
            name: "rejection_reason",
            schema: "market",
            table: "off_plan_projects",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "was_published",
            schema: "market",
            table: "off_plan_projects",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.Sql("UPDATE market.off_plan_projects SET was_published = TRUE WHERE is_published OR suspension_reason IS NOT NULL;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 19");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_rejection",
            schema: "market",
            table: "off_plan_projects",
            sql: "rejection_reason IS NULL OR (NOT was_published AND review_requested_at IS NULL AND char_length(rejection_reason) BETWEEN 1 AND 500)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_review_request",
            schema: "market",
            table: "off_plan_projects",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL OR NOT was_published");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_was_published",
            schema: "market",
            table: "off_plan_projects",
            sql: "was_published OR (NOT is_published AND suspension_reason IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 22");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_rejection",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_review_request",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_was_published",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropColumn(
            name: "rejection_reason",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropColumn(
            name: "was_published",
            schema: "market",
            table: "off_plan_projects");

        // Waiting projects are drafts again; decisions on them are not known before this migration.
        migrationBuilder.Sql("UPDATE market.off_plan_projects SET review_requested_at = NULL WHERE suspension_reason IS NULL;");
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 17;");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 20;");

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
}
