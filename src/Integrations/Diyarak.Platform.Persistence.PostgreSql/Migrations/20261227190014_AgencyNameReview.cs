using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Names of agencies can wait for moderators before visitors see them (ADR-0203).
/// </summary>
public partial class AgencyNameReview : Migration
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

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_agencies_review_request",
            schema: "market",
            table: "agencies");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 28");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 33");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_agencies_review_request",
            schema: "market",
            table: "agencies",
            sql: "review_requested_at IS NULL OR verification_status <> 2");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_agencies_review_request",
            schema: "market",
            table: "agencies");

        // Waiting agencies are public again; the approval of a name is not known before this migration.
        migrationBuilder.Sql("UPDATE market.agencies SET review_requested_at = NULL WHERE suspension_reason IS NULL;");
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 27;");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 32;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 27");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 32");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_agencies_review_request",
            schema: "market",
            table: "agencies",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL");
    }
}
