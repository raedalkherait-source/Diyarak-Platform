using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Lets a listing's review page read its own moderator decisions, newest first, without scanning
/// the whole log (ADR-0091).
/// </summary>
public partial class ModerationLogSubjectIndex : Migration
{
    private static readonly string[] SubjectColumns = ["subject_type", "subject_id", "occurred_at"];

    private static readonly bool[] SubjectDescending = [false, false, true];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ix_market_moderation_log_subject",
            schema: "market",
            table: "moderation_log",
            columns: SubjectColumns,
            descending: SubjectDescending);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_market_moderation_log_subject",
            schema: "market",
            table: "moderation_log");
    }
}
