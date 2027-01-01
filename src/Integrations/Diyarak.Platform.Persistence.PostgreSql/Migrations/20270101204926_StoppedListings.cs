using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>What a stop took down, and how it looked (ADR-0321).</summary>
public partial class StoppedListings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "stopped_listings",
            schema: "market",
            columns: table => new
            {
                listing_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                was_paused = table.Column<bool>(type: "boolean", nullable: false),
                content = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_stopped_listings", x => x.listing_id);
                table.ForeignKey(
                    name: "fk_market_stopped_listings_listing",
                    column: x => x.listing_id,
                    principalSchema: "market",
                    principalTable: "listings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_market_stopped_listings_stop",
                    column: x => x.user_id,
                    principalSchema: "market",
                    principalTable: "publishing_stops",
                    principalColumn: "user_id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_market_stopped_listings_user_id",
            schema: "market",
            table: "stopped_listings",
            column: "user_id");

        // What a moderator would look at again: everything of the listing and its property, and which photos it has. Left out is
        // what changes by itself or only asks for a review. Needs no change for a later column; such a listing then counts as changed.
        migrationBuilder.Sql("""
            CREATE FUNCTION market.listing_content(asked uuid) RETURNS text LANGUAGE sql STABLE SET timezone = 'UTC' AS $$
                SELECT md5(concat_ws('|',
                    (to_jsonb(listing) - ARRAY['version', 'review_requested_at', 'text_words', 'price_compared'])::text,
                    (SELECT (to_jsonb(property) - ARRAY['version', 'place_words'])::text FROM market.properties AS property WHERE property.id = listing.subject_id),
                    (SELECT string_agg(photo.id::text, ',' ORDER BY photo.id) FROM market.listing_photos AS photo WHERE photo.listing_id = listing.id)))
                FROM market.listings AS listing
                WHERE listing.id = asked
            $$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP FUNCTION market.listing_content(uuid);");

        migrationBuilder.DropTable(
            name: "stopped_listings",
            schema: "market");
    }
}
