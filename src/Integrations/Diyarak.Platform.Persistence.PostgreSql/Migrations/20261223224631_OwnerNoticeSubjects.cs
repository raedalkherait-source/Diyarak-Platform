using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Owner notices also cover agencies and their packages (ADR-0096): <c>listing_id</c> becomes
/// <c>subject_id</c>, and kinds 4–7 are allowed. Existing listing notices keep their rows, waiting or
/// not.
/// </summary>
public partial class OwnerNoticeSubjects : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.RenameColumn(
            name: "listing_id",
            schema: "market",
            table: "owner_notices",
            newName: "subject_id");

        migrationBuilder.RenameIndex(
            name: "ux_market_owner_notices_waiting_listing_id",
            schema: "market",
            table: "owner_notices",
            newName: "ux_market_owner_notices_waiting_subject_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 7");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Notices about agencies and packages cannot be stored as listing notices.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 3;");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.RenameColumn(
            name: "subject_id",
            schema: "market",
            table: "owner_notices",
            newName: "listing_id");

        migrationBuilder.RenameIndex(
            name: "ux_market_owner_notices_waiting_subject_id",
            schema: "market",
            table: "owner_notices",
            newName: "ux_market_owner_notices_waiting_listing_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 3");
    }
}
