using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <inheritdoc />
public partial class ListingCreatedAt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Without a default at first, because it would give every listing the time of the migration.
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            schema: "market",
            table: "listings",
            type: "timestamp with time zone",
            nullable: true);

        // The earliest time known. Older drafts have none, and are listed last.
        migrationBuilder.Sql("UPDATE market.listings SET created_at = coalesce(first_published_at, review_requested_at);");
        migrationBuilder.Sql("ALTER TABLE market.listings ALTER COLUMN created_at SET DEFAULT now();");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "created_at",
            schema: "market",
            table: "listings");
    }
}
