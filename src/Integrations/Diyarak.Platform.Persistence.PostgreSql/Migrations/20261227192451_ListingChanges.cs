using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// What changes on listings after publication is kept until a moderator has looked at it (ADR-0204).
/// </summary>
public partial class ListingChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.CreateTable(
            name: "listing_changes",
            schema: "market",
            columns: table => new
            {
                listing_id = table.Column<Guid>(type: "uuid", nullable: false),
                what = table.Column<int>(type: "integer", nullable: false),
                previous_headline = table.Column<string>(type: "text", nullable: true),
                first_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_listing_changes", x => x.listing_id);
                table.CheckConstraint("ck_market_listing_changes_what", "what BETWEEN 1 AND 15");
                table.ForeignKey(
                    name: "fk_market_listing_changes_listing",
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
            sql: "action BETWEEN 1 AND 34");

        migrationBuilder.CreateIndex(
            name: "ix_market_listing_changes_first_at",
            schema: "market",
            table: "listing_changes",
            column: "first_at");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "listing_changes",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 33;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 33");
    }
}
