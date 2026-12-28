using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>The price that a listing had when somebody saved it (ADR-0226).</summary>
public partial class SavedPrices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "saved_price_amount",
            schema: "market",
            table: "listing_favorites",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "saved_price_currency",
            schema: "market",
            table: "listing_favorites",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "saved_price_period",
            schema: "market",
            table: "listing_favorites",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "saved_price_amount",
            schema: "market",
            table: "listing_favorites");

        migrationBuilder.DropColumn(
            name: "saved_price_currency",
            schema: "market",
            table: "listing_favorites");

        migrationBuilder.DropColumn(
            name: "saved_price_period",
            schema: "market",
            table: "listing_favorites");
    }
}
