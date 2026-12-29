using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Accounts that wait to be opened with another number (ADR-0270).</summary>
public partial class PhoneTransfers : Migration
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
            name: "phone_transfers",
            schema: "identity",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                new_phone_number = table.Column<string>(type: "text", nullable: false),
                requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_phone_transfers", x => x.user_id);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 40");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 9");

        migrationBuilder.CreateIndex(
            name: "ux_phone_transfers_new_phone_number",
            schema: "identity",
            table: "phone_transfers",
            column: "new_phone_number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "phone_transfers",
            schema: "identity");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 38");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 8");
    }
}
