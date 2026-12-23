using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Notices to publishers about moderators' decisions on their listings, sent later by a worker
/// (ADR-0094). At most one notice per listing waits at a time.
/// </summary>
public partial class OwnerNotices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "owner_notices",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                listing_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                outcome = table.Column<int>(type: "integer", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_owner_notices", x => x.id);
                table.CheckConstraint("ck_market_owner_notices_kind", "kind BETWEEN 1 AND 3");
                table.CheckConstraint(
                    "ck_market_owner_notices_outcome",
                    "(outcome IS NULL) = (processed_at IS NULL) AND (outcome IS NULL OR outcome BETWEEN 1 AND 4)");
            });

        migrationBuilder.CreateIndex(
            name: "ix_market_owner_notices_waiting_recorded_at",
            schema: "market",
            table: "owner_notices",
            column: "recorded_at",
            filter: "processed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_market_owner_notices_waiting_listing_id",
            schema: "market",
            table: "owner_notices",
            column: "listing_id",
            unique: true,
            filter: "processed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "owner_notices",
            schema: "market");
    }
}
