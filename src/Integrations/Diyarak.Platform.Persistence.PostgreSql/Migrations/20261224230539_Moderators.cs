using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Moderators added from the panel by administrators, one row per account, and the moderation log
/// actions and subject for adding and removing them (ADR-0107).
/// </summary>
public partial class Moderators : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.CreateTable(
            name: "moderators",
            schema: "market",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                added_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table => table.PrimaryKey("pk_market_moderators", x => x.user_id));

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 14");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 5");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "moderators",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        // Adding and removing moderators are not known actions before this migration.
        migrationBuilder.Sql("DELETE FROM market.moderation_log WHERE action IN (13, 14) OR subject_type = 5;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 12");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 4");
    }
}
