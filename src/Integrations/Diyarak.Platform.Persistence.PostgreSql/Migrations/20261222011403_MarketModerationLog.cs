using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <inheritdoc />
public partial class MarketModerationLog : Migration
{
    private static readonly string[] OccurredAtIdColumns = ["occurred_at", "id"];

    // An empty array means every column is descending.
    private static readonly bool[] AllDescending = [];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "moderation_log",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                moderator_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<int>(type: "integer", nullable: false),
                subject_type = table.Column<int>(type: "integer", nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                details = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_moderation_log", x => x.id);
                table.CheckConstraint("ck_market_moderation_log_action", "action BETWEEN 1 AND 9");
                table.CheckConstraint("ck_market_moderation_log_subject_type", "subject_type BETWEEN 1 AND 3");
            });

        migrationBuilder.CreateIndex(
            name: "ix_market_moderation_log_occurred_at_id",
            schema: "market",
            table: "moderation_log",
            columns: OccurredAtIdColumns,
            descending: AllDescending);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "moderation_log",
            schema: "market");
    }
}
