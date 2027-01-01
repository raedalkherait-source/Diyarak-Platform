using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Accounts that may publish nothing (ADR-0310).</summary>
public partial class PublishingStops : Migration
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

        migrationBuilder.CreateTable(
            name: "publishing_stops",
            schema: "market",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                stopped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_publishing_stops", x => x.user_id);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 30");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 43");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The earlier checks do not allow them.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 28; DELETE FROM market.moderation_log WHERE action > 41;");

        migrationBuilder.DropTable(
            name: "publishing_stops",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 28");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 41");
    }
}
