using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Whether a code confirmed the number of a contractor's profile (ADR-0195).</summary>
public partial class ContractorPhoneConfirmation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "phone_confirmed_by_code",
            schema: "market",
            table: "contractors",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "phone_confirmed_by_code",
            schema: "market",
            table: "contractors");
    }
}
