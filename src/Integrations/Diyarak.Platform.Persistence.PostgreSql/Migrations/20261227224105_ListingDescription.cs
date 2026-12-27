using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>What publishers say about a property in their own words (ADR-0218).</summary>
public partial class ListingDescription : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listing_changes_what",
            schema: "market",
            table: "listing_changes");

        migrationBuilder.AddColumn<string>(
            name: "description",
            schema: "market",
            table: "listings",
            type: "text",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_description",
            schema: "market",
            table: "listings",
            sql: "char_length(description) BETWEEN 1 AND 3000");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listing_changes_what",
            schema: "market",
            table: "listing_changes",
            sql: "what BETWEEN 1 AND 31");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // A new text is a change that the older version does not know.
        migrationBuilder.Sql(
            """
            DELETE FROM market.listing_changes WHERE what = 16;
            UPDATE market.listing_changes SET what = what - 16 WHERE what > 16;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_description",
            schema: "market",
            table: "listings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listing_changes_what",
            schema: "market",
            table: "listing_changes");

        migrationBuilder.DropColumn(
            name: "description",
            schema: "market",
            table: "listings");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listing_changes_what",
            schema: "market",
            table: "listing_changes",
            sql: "what BETWEEN 1 AND 15");
    }
}
