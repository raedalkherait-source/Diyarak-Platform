using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// When a listing was closed (ADR-0113). Visitors see for 90 days from then that it was sold or rented.
/// Listings closed before this migration keep no time, and visitors never see anything of them: their
/// publishers were told so when they closed them.
/// </summary>
public partial class ListingClosedAt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "closed_at",
            schema: "market",
            table: "listings",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listings_closed_at",
            schema: "market",
            table: "listings",
            sql: "status = 4 OR closed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listings_closed_at",
            schema: "market",
            table: "listings");

        migrationBuilder.DropColumn(
            name: "closed_at",
            schema: "market",
            table: "listings");
    }
}
