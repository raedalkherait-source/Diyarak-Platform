using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>How the photos of listings look, to find copies (ADR-0313).</summary>
public partial class PhotoFingerprints : Migration
{
    private static readonly string[] FingerprintAndListingId = ["fingerprint", "listing_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long[]>(
            name: "photo_fingerprints",
            schema: "market",
            table: "publishing_stops",
            type: "bigint[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.AddColumn<long>(
            name: "fingerprint",
            schema: "market",
            table: "listing_photos",
            type: "bigint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_market_listing_photos_fingerprint",
            schema: "market",
            table: "listing_photos",
            columns: FingerprintAndListingId,
            filter: "fingerprint IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_listing_photos_fingerprint",
            schema: "market",
            table: "listing_photos");

        migrationBuilder.DropColumn(
            name: "photo_fingerprints",
            schema: "market",
            table: "publishing_stops");

        migrationBuilder.DropColumn(
            name: "fingerprint",
            schema: "market",
            table: "listing_photos");
    }
}
