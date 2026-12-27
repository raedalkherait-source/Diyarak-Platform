using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Visitors' reports on agencies, why moderators took an agency down, and the notices and the actions of
/// the moderation log for both (ADR-0196).
/// </summary>
public partial class AgencySuspension : Migration
{
    private static readonly string[] AgencyIdCreatedAt = ["agency_id", "created_at"];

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

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "review_requested_at",
            schema: "market",
            table: "agencies",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "suspension_reason",
            schema: "market",
            table: "agencies",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "agency_reports",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                agency_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<int>(type: "integer", nullable: false),
                comment = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_agency_reports", x => x.id);
                table.CheckConstraint("ck_market_agency_reports_comment_length", "comment IS NULL OR char_length(comment) <= 500");
                table.CheckConstraint("ck_market_agency_reports_reason", "reason BETWEEN 1 AND 5");
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 25");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 30");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_agencies_review_request",
            schema: "market",
            table: "agencies",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_agencies_suspension",
            schema: "market",
            table: "agencies",
            sql: "suspension_reason IS NULL OR (verification_status = 0 AND char_length(suspension_reason) BETWEEN 1 AND 500)");

        migrationBuilder.CreateIndex(
            name: "ix_market_agency_reports_agency_id_created_at",
            schema: "market",
            table: "agency_reports",
            columns: AgencyIdCreatedAt);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "agency_reports",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_agencies_review_request",
            schema: "market",
            table: "agencies");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_agencies_suspension",
            schema: "market",
            table: "agencies");

        migrationBuilder.DropColumn(
            name: "review_requested_at",
            schema: "market",
            table: "agencies");

        migrationBuilder.DropColumn(
            name: "suspension_reason",
            schema: "market",
            table: "agencies");

        // Decisions about suspended agencies are not known before this migration.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 22;");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 26;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 22");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 26");
    }
}
