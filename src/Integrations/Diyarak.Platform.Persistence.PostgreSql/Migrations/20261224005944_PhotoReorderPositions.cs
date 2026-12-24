using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Lets a photo reorder park photos at positions 30-59 for a moment inside its transaction, so the
/// unique position index never sees two photos swap (ADR-0099). Saved positions stay 0-29.
/// </summary>
public partial class PhotoReorderPositions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listing_photos_position_range",
            schema: "market",
            table: "listing_photos");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listing_photos_position_range",
            schema: "market",
            table: "listing_photos",
            sql: "position >= 0 AND position < 60");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_listing_photos_position_range",
            schema: "market",
            table: "listing_photos");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_listing_photos_position_range",
            schema: "market",
            table: "listing_photos",
            sql: "position >= 0 AND position < 30");
    }
}
