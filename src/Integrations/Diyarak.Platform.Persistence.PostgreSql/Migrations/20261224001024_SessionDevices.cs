using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Records the browser family and operating system of each session (ADR-0098). Existing sessions
/// keep both empty and show as an unknown device until they are replaced by a new sign-in.
/// </summary>
public partial class SessionDevices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "browser",
            schema: "identity",
            table: "user_sessions",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "platform",
            schema: "identity",
            table: "user_sessions",
            type: "smallint",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_user_sessions_device",
            schema: "identity",
            table: "user_sessions",
            sql: "(browser IS NULL AND platform IS NULL) OR (browser IS NOT NULL AND platform IS NOT NULL AND browser BETWEEN 0 AND 6 AND platform BETWEEN 0 AND 6)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_user_sessions_device",
            schema: "identity",
            table: "user_sessions");

        migrationBuilder.DropColumn(
            name: "browser",
            schema: "identity",
            table: "user_sessions");

        migrationBuilder.DropColumn(
            name: "platform",
            schema: "identity",
            table: "user_sessions");
    }
}
