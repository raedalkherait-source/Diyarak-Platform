using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Review before publication (ADR-0108): listings waiting for a moderator (status 6) have no
/// publication time and keep their submission time in <c>review_requested_at</c>; rejected drafts
/// keep the moderator's note; and the log actions and owner notices for approving and rejecting.
/// </summary>
public partial class ReviewBeforePublication : Migration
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
            name: "ck_market_listings_first_published_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_moderation_note",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_review_requested_at",
            schema: "market",
            table: "listings");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 9");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 16");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_first_published_at",
            schema: "market",
            table: "listings",
            sql: "(status IN (1, 6)) = (first_published_at IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_moderation_note",
            schema: "market",
            table: "listings",
            sql: "(status <> 5 OR moderation_note IS NOT NULL) AND (status IN (1, 5) OR moderation_note IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_review_requested_at",
            schema: "market",
            table: "listings",
            sql: "(status IN (5, 6) OR review_requested_at IS NULL) AND (status <> 6 OR review_requested_at IS NOT NULL)");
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
            name: "ck_market_listings_first_published_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_moderation_note",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_review_requested_at",
            schema: "market",
            table: "listings");

        // The previous version knows neither status: waiting listings return to Draft, rejected
        // drafts lose their note, and the new log entries and notices are removed.
        migrationBuilder.Sql("UPDATE market.listings SET status = 1, review_requested_at = NULL WHERE status = 6;");
        migrationBuilder.Sql("UPDATE market.listings SET moderation_note = NULL WHERE status = 1 AND moderation_note IS NOT NULL;");
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind IN (8, 9);");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action IN (15, 16);");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 7");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 14");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_first_published_at",
            schema: "market",
            table: "listings",
            sql: "(status = 1) = (first_published_at IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_moderation_note",
            schema: "market",
            table: "listings",
            sql: "(status = 5) = (moderation_note IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_review_requested_at",
            schema: "market",
            table: "listings",
            sql: "review_requested_at IS NULL OR status = 5");
    }
}
