using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Photos of contractors' work, in a table of their own (ADR-0215).</summary>
public partial class ContractorPhotos : Migration
{
    private static readonly string[] ContractorAndPosition = ["contractor_id", "position"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "contractor_photos",
            schema: "market",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contractor_id = table.Column<Guid>(type: "uuid", nullable: false),
                storage_key = table.Column<string>(type: "text", nullable: false),
                format = table.Column<int>(type: "integer", nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_contractor_photos", x => x.id);
                table.CheckConstraint("ck_market_contractor_photos_position_range", "position >= 0 AND position < 60");
                table.CheckConstraint("ck_market_contractor_photos_size_range", "size_bytes > 0 AND size_bytes <= 10485760");
            });

        migrationBuilder.CreateIndex(
            name: "ux_market_contractor_photos_contractor_id_position",
            schema: "market",
            table: "contractor_photos",
            columns: ContractorAndPosition,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_market_contractor_photos_storage_key",
            schema: "market",
            table: "contractor_photos",
            column: "storage_key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The older version does not say what was new, and cannot show it: a change of photos alone is forgotten.
        migrationBuilder.Sql("UPDATE market.contractors SET changed_what = NULL, previous_name = NULL, changed_first_at = NULL, changed_last_at = NULL WHERE changed_what = 16;");
        migrationBuilder.Sql("UPDATE market.contractors SET changed_what = changed_what - 16 WHERE changed_what > 16;");

        migrationBuilder.DropTable(
            name: "contractor_photos",
            schema: "market");
    }
}
