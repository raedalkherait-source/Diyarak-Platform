using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>How the photos of contractors' work look, to find copies (ADR-0327).</summary>
public partial class ContractorPhotoFingerprints : Migration
{
    private static readonly string[] FingerprintAndContractorId = ["fingerprint", "contractor_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "fingerprint",
            schema: "market",
            table: "contractor_photos",
            type: "bigint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_market_contractor_photos_fingerprint",
            schema: "market",
            table: "contractor_photos",
            columns: FingerprintAndContractorId,
            filter: "fingerprint IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_contractor_photos_fingerprint",
            schema: "market",
            table: "contractor_photos");

        migrationBuilder.DropColumn(
            name: "fingerprint",
            schema: "market",
            table: "contractor_photos");
    }
}
