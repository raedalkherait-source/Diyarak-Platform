using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Owner notices about packages that end soon (ADR-0163).</summary>
public partial class EndingPackageNotices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 14");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The old check does not know this notice.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 13;");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 13");
    }
}
