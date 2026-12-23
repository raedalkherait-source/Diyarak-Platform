using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Lets the publisher of a suspended listing ask for a review again, and lets moderators keep a
/// listing suspended with a new note (ADR-0093).
/// </summary>
public partial class ListingReviewRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "review_requested_at",
            schema: "market",
            table: "listings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_review_requested_at",
            schema: "market",
            table: "listings",
            sql: "review_requested_at IS NULL OR status = 5");

        // 11: a moderator kept a suspended listing hidden with a new note.
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 11");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        // The older schema cannot hold these entries, so rolling back removes them.
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action = 11;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 10");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_review_requested_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropColumn(
            name: "review_requested_at",
            schema: "market",
            table: "listings");
    }
}
