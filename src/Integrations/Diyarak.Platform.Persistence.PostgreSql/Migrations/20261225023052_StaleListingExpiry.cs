using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Stale listing expiry (ADR-0110):
/// <list type="bullet">
/// <item>when the publisher last confirmed a listing;</item>
/// <item>when Diyarak asked them to confirm it;</item>
/// <item>when it was paused because nobody did;</item>
/// <item>the owner notices that ask and tell them.</item>
/// </list>
/// Listings published before this migration count as confirmed when it runs. Publishers are always
/// asked a week before a listing is paused, so turning expiry on never pauses listings without
/// warning.
/// </summary>
public partial class StaleListingExpiry : Migration
{
    private static readonly string[] StatusConfirmedAt = ["status", "confirmed_at"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "confirmation_requested_at",
            schema: "market",
            table: "listings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "confirmed_at",
            schema: "market",
            table: "listings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "expired_at",
            schema: "market",
            table: "listings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.Sql("UPDATE market.listings SET confirmed_at = now() WHERE status NOT IN (1, 6);");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 11");

        migrationBuilder.CreateIndex(
            name: "ix_market_listings_status_confirmed_at",
            schema: "market",
            table: "listings",
            columns: StatusConfirmedAt);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_confirmation_requested_at",
            schema: "market",
            table: "listings",
            sql: "status = 2 OR confirmation_requested_at IS NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_confirmed_at",
            schema: "market",
            table: "listings",
            sql: "(status IN (1, 6)) = (confirmed_at IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_expired_at",
            schema: "market",
            table: "listings",
            sql: "status = 3 OR expired_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropIndex(
            name: "ix_market_listings_status_confirmed_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_confirmation_requested_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_confirmed_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_expired_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropColumn(
            name: "confirmation_requested_at",
            schema: "market",
            table: "listings");

        // Expired listings stay paused, as if their publisher had paused them.
        migrationBuilder.DropColumn(
            name: "confirmed_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropColumn(
            name: "expired_at",
            schema: "market",
            table: "listings");

        // The older code cannot read these kinds.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind IN (10, 11);");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 9");
    }
}
