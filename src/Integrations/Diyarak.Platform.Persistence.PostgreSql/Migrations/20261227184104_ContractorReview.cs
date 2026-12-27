using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Drafts of contractor profiles can wait for moderators before their first publication (ADR-0202).
/// </summary>
public partial class ContractorReview : Migration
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
            name: "ck_market_contractors_review_request",
            schema: "market",
            table: "contractors");

        migrationBuilder.AddColumn<string>(
            name: "rejection_reason",
            schema: "market",
            table: "contractors",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "was_published",
            schema: "market",
            table: "contractors",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.Sql("UPDATE market.contractors SET was_published = TRUE WHERE is_published OR suspension_reason IS NOT NULL;");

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
            name: "ck_market_contractors_rejection",
            schema: "market",
            table: "contractors",
            sql: "rejection_reason IS NULL OR (NOT was_published AND review_requested_at IS NULL AND char_length(rejection_reason) BETWEEN 1 AND 500)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_review_request",
            schema: "market",
            table: "contractors",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL OR NOT was_published");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_was_published",
            schema: "market",
            table: "contractors",
            sql: "was_published OR (NOT is_published AND suspension_reason IS NULL)");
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
            name: "ck_market_contractors_rejection",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_review_request",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_was_published",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "rejection_reason",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "was_published",
            schema: "market",
            table: "contractors");

        // Waiting profiles are drafts again; decisions on them are not known before this migration.
        migrationBuilder.Sql("UPDATE market.contractors SET review_requested_at = NULL WHERE suspension_reason IS NULL;");
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 25;");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 30;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 25");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 30");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_review_request",
            schema: "market",
            table: "contractors",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL");
    }
}
