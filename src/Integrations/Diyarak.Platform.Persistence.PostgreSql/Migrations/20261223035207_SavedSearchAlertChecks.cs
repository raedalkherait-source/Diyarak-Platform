using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Records when an alert run last checked each user, so capped runs take the least recently checked
/// users first instead of the same ones every time (ADR-0092). Existing rows start unchecked, so
/// every subscriber is reached once before anyone is checked twice.
/// </summary>
public partial class SavedSearchAlertChecks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "last_alert_checked_at",
            schema: "market",
            table: "saved_searches",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "last_alert_checked_at",
            schema: "market",
            table: "saved_searches");
    }
}
