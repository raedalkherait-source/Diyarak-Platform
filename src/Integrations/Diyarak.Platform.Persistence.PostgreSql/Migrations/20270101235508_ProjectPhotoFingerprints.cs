using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>How the photos of projects look, to find copies (ADR-0328).</summary>
public partial class ProjectPhotoFingerprints : Migration
{
    private static readonly string[] FingerprintAndProjectId = ["fingerprint", "project_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "fingerprint",
            schema: "market",
            table: "project_photos",
            type: "bigint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_market_project_photos_fingerprint",
            schema: "market",
            table: "project_photos",
            columns: FingerprintAndProjectId,
            filter: "fingerprint IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_project_photos_fingerprint",
            schema: "market",
            table: "project_photos");

        migrationBuilder.DropColumn(
            name: "fingerprint",
            schema: "market",
            table: "project_photos");
    }
}
