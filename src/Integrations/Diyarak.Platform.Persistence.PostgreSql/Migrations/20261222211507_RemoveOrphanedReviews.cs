using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Diyarak.Platform.Persistence.PostgreSql.Migrations;

/// <summary>
/// Removes reviews whose contractor or agency no longer exists. Deleting a contractor profile used
/// to leave its reviews behind; it now removes them with the profile (ADR-0089).
/// </summary>
public partial class RemoveOrphanedReviews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DELETE FROM market.reviews AS review
            WHERE (review.subject_type = 1
                   AND NOT EXISTS (SELECT 1 FROM market.contractors AS contractor WHERE contractor.id = review.subject_id))
               OR (review.subject_type = 2
                   AND NOT EXISTS (SELECT 1 FROM market.agencies AS agency WHERE agency.id = review.subject_id));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The removed reviews were about profiles that no longer exist; there is nothing to restore.
    }
}
