using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Visitors' reports on reviews, kept until a moderator removes the review or dismisses them, and
/// the moderation log action for dismissing them (ADR-0102).
/// </summary>
public partial class ReviewReports : Migration
{
    private static readonly string[] ReviewIdCreatedAt = ["review_id", "created_at"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.CreateTable(
            name: "review_reports",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                review_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<int>(type: "integer", nullable: false),
                comment = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_review_reports", x => x.id);
                table.CheckConstraint("ck_market_review_reports_comment_length", "comment IS NULL OR char_length(comment) <= 500");
                table.CheckConstraint("ck_market_review_reports_reason", "reason BETWEEN 1 AND 5");
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 12");

        migrationBuilder.CreateIndex(
            name: "ix_market_review_reports_review_id_created_at",
            schema: "market",
            table: "review_reports",
            columns: ReviewIdCreatedAt);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "review_reports",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        // Dismissed review reports are not a known action before this migration.
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action = 12;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 11");
    }
}
