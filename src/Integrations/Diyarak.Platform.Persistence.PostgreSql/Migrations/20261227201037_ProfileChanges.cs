using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>What owners change on published projects and contractor profiles waits for moderators (ADR-0208).</summary>
public partial class ProfileChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "changed_first_at",
            schema: "market",
            table: "off_plan_projects",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "changed_last_at",
            schema: "market",
            table: "off_plan_projects",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "changed_what",
            schema: "market",
            table: "off_plan_projects",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "previous_name",
            schema: "market",
            table: "off_plan_projects",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "changed_first_at",
            schema: "market",
            table: "contractors",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "changed_last_at",
            schema: "market",
            table: "contractors",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "changed_what",
            schema: "market",
            table: "contractors",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "previous_name",
            schema: "market",
            table: "contractors",
            type: "text",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_off_plan_projects_changes",
            schema: "market",
            table: "off_plan_projects",
            sql: "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 15 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 37");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_changes",
            schema: "market",
            table: "contractors",
            sql: "(changed_what IS NULL AND previous_name IS NULL AND changed_first_at IS NULL AND changed_last_at IS NULL) OR (changed_what IS NOT NULL AND changed_what BETWEEN 1 AND 15 AND changed_first_at IS NOT NULL AND changed_last_at IS NOT NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Decisions that the older version does not know.
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action IN (36, 37);");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_off_plan_projects_changes",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_changes",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "changed_first_at",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropColumn(
            name: "changed_last_at",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropColumn(
            name: "changed_what",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropColumn(
            name: "previous_name",
            schema: "market",
            table: "off_plan_projects");

        migrationBuilder.DropColumn(
            name: "changed_first_at",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "changed_last_at",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "changed_what",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "previous_name",
            schema: "market",
            table: "contractors");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 35");
    }
}
