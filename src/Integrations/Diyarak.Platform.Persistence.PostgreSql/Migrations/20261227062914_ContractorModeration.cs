using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Visitors' reports on contractors, why moderators took a profile down, and the notices and the actions of
/// the moderation log for both (ADR-0194).
/// </summary>
public partial class ContractorModeration : Migration
{
    private static readonly string[] ContractorIdCreatedAt = ["contractor_id", "created_at"];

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

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "review_requested_at",
            schema: "market",
            table: "contractors",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "suspension_reason",
            schema: "market",
            table: "contractors",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "contractor_reports",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<int>(type: "integer", nullable: false),
                comment = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_contractor_reports", x => x.id);
                table.CheckConstraint("ck_market_contractor_reports_comment_length", "comment IS NULL OR char_length(comment) <= 500");
                table.CheckConstraint("ck_market_contractor_reports_reason", "reason BETWEEN 1 AND 5");
            });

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

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 7");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_review_request",
            schema: "market",
            table: "contractors",
            sql: "review_requested_at IS NULL OR suspension_reason IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_contractors_suspension",
            schema: "market",
            table: "contractors",
            sql: "suspension_reason IS NULL OR (NOT is_published AND char_length(suspension_reason) BETWEEN 1 AND 500)");

        migrationBuilder.CreateIndex(
            name: "ix_market_contractor_reports_contractor_id_created_at",
            schema: "market",
            table: "contractor_reports",
            columns: ContractorIdCreatedAt);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "contractor_reports",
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
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_review_request",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_contractors_suspension",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "review_requested_at",
            schema: "market",
            table: "contractors");

        migrationBuilder.DropColumn(
            name: "suspension_reason",
            schema: "market",
            table: "contractors");

        // Decisions about contractors are not known before this migration.
        migrationBuilder.Sql("DELETE FROM market.owner_notices WHERE kind > 19;");
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action > 22 OR subject_type > 6;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_owner_notices_kind",
            schema: "market",
            table: "owner_notices",
            sql: "kind BETWEEN 1 AND 19");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 22");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 6");
    }
}
