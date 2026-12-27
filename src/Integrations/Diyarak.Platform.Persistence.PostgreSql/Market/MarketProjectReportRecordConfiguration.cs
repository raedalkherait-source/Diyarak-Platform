using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketProjectReportRecordConfiguration
    : IEntityTypeConfiguration<MarketProjectReportRecord>
{
    public void Configure(EntityTypeBuilder<MarketProjectReportRecord> builder)
    {
        // No foreign key, as for the other market tables (ADR-0064): the paths that delete a project
        // delete its reports too.
        builder.ToTable(
            "project_reports",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "ck_market_project_reports_reason",
                    "reason BETWEEN 1 AND 5");
                tableBuilder.HasCheckConstraint(
                    "ck_market_project_reports_comment_length",
                    "comment IS NULL OR char_length(comment) <= 500");
            });

        builder.HasKey(record => record.Id).HasName("pk_market_project_reports");

        // Serves the hourly cap, the latest reports of a project and deleting them.
        builder.HasIndex(record => new { record.ProjectId, record.CreatedAt })
            .HasDatabaseName("ix_market_project_reports_project_id_created_at");

        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.ProjectId).HasColumnName("project_id").HasColumnType("uuid");
        builder.Property(record => record.Reason).HasColumnName("reason").HasColumnType("integer");
        builder.Property(record => record.Comment).HasColumnName("comment").HasColumnType("text");
        builder.Property(record => record.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
    }
}
