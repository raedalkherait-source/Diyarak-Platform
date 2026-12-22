using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <inheritdoc />
public partial class ReviewModeration : Migration
{
    private static readonly string[] CreatedAtIdColumns = ["created_at", "id"];

    // An empty array means every column is descending.
    private static readonly bool[] AllDescending = [];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.CreateIndex(
            name: "ix_market_reviews_created_at_id",
            schema: "market",
            table: "reviews",
            columns: CreatedAtIdColumns,
            descending: AllDescending);

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 10");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 4");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_reviews_created_at_id",
            schema: "market",
            table: "reviews");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_action",
            schema: "market",
            table: "moderation_log",
            sql: "action BETWEEN 1 AND 9");

        migrationBuilder.AddCheckConstraint(
            name: "ck_market_moderation_log_subject_type",
            schema: "market",
            table: "moderation_log",
            sql: "subject_type BETWEEN 1 AND 3");
    }
}
