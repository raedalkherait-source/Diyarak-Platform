using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Sign-in codes that no SMS provider took (ADR-0120).</summary>
public partial class ChallengeDeliveryFailed : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "delivery_failed",
            schema: "identity",
            table: "phone_verification_challenges",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "delivery_failed",
            schema: "identity",
            table: "phone_verification_challenges");
    }
}
