using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>The words that listings are found by (ADR-0219).</summary>
public partial class ListingWords : Migration
{
    private const string BackfillFunction =
        """
        CREATE FUNCTION market.listing_words_backfill(typed text) RETURNS SETOF text LANGUAGE sql AS $$
            WITH simple AS (
                SELECT regexp_replace(
                    translate(
                        lower(regexp_replace(normalize(typed, NFKC), '[\u0610-\u061A\u0640\u064B-\u065F\u0670\u0621\u200B-\u200F]', '', 'g')),
                        'أإآٱةىئیؤک٠١٢٣٤٥٦٧٨٩۰۱۲۳۴۵۶۷۸۹',
                        'ااااهيييوك01234567890123456789'),
                    '[^a-z0-9\u00DF-\u024F\u0620-\u064A\u066E-\u06D3]+', ' ', 'g') AS text),
            words AS (
                SELECT DISTINCT word FROM simple, regexp_split_to_table(simple.text, ' ') AS split(word) WHERE word <> ''),
            without_and AS (
                SELECT word FROM words
                UNION SELECT substr(word, 2) FROM words WHERE word ~ '^[وف]' AND length(word) > 3),
            without_preposition AS (
                SELECT word FROM without_and
                UNION SELECT substr(word, 2) FROM without_and WHERE word ~ '^[بكل]' AND length(word) > 3
                UNION SELECT substr(word, 3) FROM without_and WHERE word LIKE 'لل%' AND length(word) > 4),
            without_article AS (
                SELECT CASE WHEN length(word) >= 4 AND word LIKE 'ال%' THEN substr(word, 3) ELSE word END AS word
                FROM without_preposition)
            SELECT DISTINCT CASE WHEN length(word) > 3 AND word LIKE '%ه' THEN left(word, -1) ELSE word END FROM without_article;
        $$;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string[]>(
            name: "text_words",
            schema: "market",
            table: "listings",
            type: "text[]",
            nullable: false,
            defaultValue: Array.Empty<string>());

        // Listings saved before get the words that ListingWords.Of gives them.
        migrationBuilder.Sql(BackfillFunction);
        migrationBuilder.Sql(
            """
            UPDATE market.listings AS listing
            SET text_words = COALESCE((
                SELECT array_agg(word) FROM market.listing_words_backfill(concat_ws(' ', listing.headline, listing.description)) AS found(word)), '{}');
            """);
        migrationBuilder.Sql("DROP FUNCTION market.listing_words_backfill(text);");

        migrationBuilder.CreateIndex(
            name: "ix_market_listings_text_words",
            schema: "market",
            table: "listings",
            column: "text_words")
            .Annotation("Npgsql:IndexMethod", "gin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_listings_text_words",
            schema: "market",
            table: "listings");

        migrationBuilder.DropColumn(
            name: "text_words",
            schema: "market",
            table: "listings");
    }
}
