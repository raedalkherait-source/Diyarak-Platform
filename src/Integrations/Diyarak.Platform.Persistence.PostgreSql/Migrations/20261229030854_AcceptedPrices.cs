using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Unusual prices that a moderator found right (ADR-0272).</summary>
public partial class AcceptedPrices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.CreateTable(
            name: "accepted_prices",
            schema: "market",
            columns: table => new
            {
                listing_id = table.Column<Guid>(type: "uuid", nullable: false),
                transaction_intent = table.Column<int>(type: "integer", nullable: false),
                currency = table.Column<string>(type: "text", nullable: false),
                price_per_square_meter = table.Column<decimal>(type: "numeric", nullable: false),
                accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_accepted_prices", x => x.listing_id);
                table.ForeignKey(
                    name: "fk_market_accepted_prices_listing",
                    column: x => x.listing_id,
                    principalSchema: "market",
                    principalTable: "listings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 41");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "accepted_prices",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 40");
    }
}
