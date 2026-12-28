using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>What the owner of a contractor profile or an agency answers to a review (ADR-0256).</summary>
public partial class ReviewReplies : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "replied_at",
            schema: "market",
            table: "reviews",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "reply",
            schema: "market",
            table: "reviews",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_reviews_reply",
            schema: "market",
            table: "reviews",
            sql: "(reply IS NULL) = (replied_at IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 38");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_reviews_reply",
            schema: "market",
            table: "reviews");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropColumn(
            name: "replied_at",
            schema: "market",
            table: "reviews");

        migrationBuilder.DropColumn(
            name: "reply",
            schema: "market",
            table: "reviews");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 37");
    }
}
