using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>What a rent is paid for, and the price that listings are compared by (ADR-0224).</summary>
public partial class RentPeriods : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "price_period",
            schema: "market",
            table: "listings",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "price_compared",
            schema: "market",
            table: "listings",
            type: "numeric",
            nullable: true);

        // No listing says a period yet.
        migrationBuilder.Sql("UPDATE market.listings SET price_compared = price_amount;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "price_compared",
            schema: "market",
            table: "listings");

        migrationBuilder.DropColumn(
            name: "price_period",
            schema: "market",
            table: "listings");
    }
}
