using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>Accounts with the number of a stopped one (ADR-0311).</summary>
public partial class ReusedNumbers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddColumn<string[]>(
            name: "number_keys",
            schema: "market",
            table: "publishing_stops",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.CreateTable(
            name: "cleared_numbers",
            schema: "market",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                number_key = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                cleared_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_cleared_numbers", x => new { x.user_id, x.number_key });
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 44");

        // Nine digits are a Syrian number without 0, +963 or 00963, however somebody typed it.
        migrationBuilder.Sql("""
            CREATE FUNCTION market.number_key(typed text) RETURNS text LANGUAGE sql IMMUTABLE AS $$
                SELECT CASE WHEN length(digits) >= 7 THEN right(digits, 9) END
                FROM (SELECT regexp_replace(typed, '[^0-9]', '', 'g') AS digits) AS cleaned
            $$;

            CREATE INDEX ix_market_contact_phones_number_key ON market.contact_phones (market.number_key(phone_number));
            CREATE INDEX ix_market_contractors_number_key ON market.contractors (market.number_key(phone));

            UPDATE market.publishing_stops AS stop SET number_keys = ARRAY(
                SELECT market.number_key(phone_number) FROM market.contact_phones WHERE user_id = stop.user_id AND market.number_key(phone_number) IS NOT NULL
                UNION SELECT market.number_key(phone) FROM market.contractors WHERE owner_user_id = stop.user_id AND market.number_key(phone) IS NOT NULL);

            CREATE VIEW market.reused_numbers AS
            SELECT used.user_id, stop.user_id AS stopped_user_id, used.number_key
            FROM (SELECT user_id, unnest(number_keys) AS number_key FROM market.publishing_stops) AS stop
            JOIN (
                SELECT user_id, market.number_key(phone_number) AS number_key FROM market.contact_phones
                UNION ALL
                SELECT owner_user_id, market.number_key(phone) FROM market.contractors
            ) AS used ON used.number_key = stop.number_key AND used.user_id <> stop.user_id
            WHERE NOT EXISTS (SELECT FROM market.publishing_stops AS own WHERE own.user_id = used.user_id)
                AND NOT EXISTS (SELECT FROM market.cleared_numbers AS cleared WHERE cleared.user_id = used.user_id AND cleared.number_key = used.number_key);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The earlier check does not allow them.
        migrationBuilder.Sql("""
            DELETE FROM market.moderation_log WHERE action > 43;
            DROP VIEW market.reused_numbers;
            DROP INDEX market.ix_market_contact_phones_number_key, market.ix_market_contractors_number_key;
            DROP FUNCTION market.number_key(text);
            """);

        migrationBuilder.DropTable(
            name: "cleared_numbers",
            schema: "market");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropColumn(
            name: "number_keys",
            schema: "market",
            table: "publishing_stops");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 43");
    }
}
