using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Photo files waiting to be deleted from the storage (ADR-0116).</summary>
public partial class PhotoFileDeletions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "photo_file_deletions",
            schema: "market",
            columns: table => new
            {
                storage_key = table.Column<string>(type: "text", nullable: false),
                queued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_photo_file_deletions", x => x.storage_key);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "photo_file_deletions",
            schema: "market");
    }
}
