using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// The refresh token a session gave up because its answer seemed lost (ADR-0114). Existing sessions
/// have none.
/// </summary>
public partial class UserSessionReplacedToken : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "replaced_token_hash",
            schema: "identity",
            table: "user_sessions",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "replaced_token_hash",
            schema: "identity",
            table: "user_sessions");
    }
}
