using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <inheritdoc />
public partial class PlaceWords : Migration
{
    private const string BackfillFunction =
        """
        CREATE FUNCTION market.place_words_backfill(name text) RETURNS SETOF text LANGUAGE sql AS $$
            WITH simple AS (
                SELECT regexp_replace(
                    translate(
                        lower(regexp_replace(normalize(name, NFKC), '[\u0610-\u061A\u0640\u064B-\u065F\u0670\u0621\u200B-\u200F]', '', 'g')),
                        'أإآٱةىئیؤک٠١٢٣٤٥٦٧٨٩۰۱۲۳۴۵۶۷۸۹',
                        'ااااهيييوك01234567890123456789'),
                    '[^a-z0-9\u00DF-\u024F\u0620-\u064A\u066E-\u06D3]+', ' ', 'g') AS text),
            every AS (
                SELECT written, CASE WHEN length(written) >= 4 AND written LIKE 'ال%' THEN substr(written, 3) ELSE written END AS bare, position
                FROM simple, regexp_split_to_table(simple.text, ' ') WITH ORDINALITY AS split(written, position)
                WHERE written <> ''),
            specific AS (
                SELECT * FROM every
                WHERE bare NOT IN ('حي', 'منطقه') OR NOT EXISTS (SELECT 1 FROM every WHERE bare NOT IN ('حي', 'منطقه'))),
            numbered AS (
                SELECT bare, written, lead(written) OVER (ORDER BY position) AS next, row_number() OVER (ORDER BY position) AS number
                FROM specific)
            SELECT bare FROM numbered
            UNION SELECT bare || next FROM numbered WHERE next IS NOT NULL
            UNION SELECT string_agg(CASE WHEN number = 1 THEN bare ELSE written END, '' ORDER BY number) FROM numbered HAVING count(*) > 0;
        $$;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string[]>(
            name: "place_words",
            schema: "market",
            table: "properties",
            type: "text[]",
            nullable: false,
            defaultValue: Array.Empty<string>());

        // Properties saved before get the words that PlaceName.SearchWords gives them.
        migrationBuilder.Sql(BackfillFunction);
        migrationBuilder.Sql(
            """
            UPDATE market.properties AS property
            SET place_words = COALESCE((
                SELECT array_agg(DISTINCT word)
                FROM (
                    SELECT word FROM market.place_words_backfill(property.district) AS district(word)
                    UNION ALL
                    SELECT word FROM market.place_words_backfill(property.city) AS city(word)) AS words), '{}');
            """);
        migrationBuilder.Sql("DROP FUNCTION market.place_words_backfill(text);");

        migrationBuilder.CreateIndex(
            name: "ix_market_properties_place_words",
            schema: "market",
            table: "properties",
            column: "place_words")
            .Annotation("Npgsql:IndexMethod", "gin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_properties_place_words",
            schema: "market",
            table: "properties");

        migrationBuilder.DropColumn(
            name: "place_words",
            schema: "market",
            table: "properties");
    }
}
