using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketAgencyReportRecordConfiguration
    : IEntityTypeConfiguration<MarketAgencyReportRecord>
{
    public void Configure(EntityTypeBuilder<MarketAgencyReportRecord> builder)
    {
        // No foreign key, as for the other market tables (ADR-0064): the paths that delete an agency
        // delete the reports too.
        builder.ToTable(
            "agency_reports",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "ck_market_agency_reports_reason",
                    "reason BETWEEN 1 AND 5");
                tableBuilder.HasCheckConstraint(
                    "ck_market_agency_reports_comment_length",
                    "comment IS NULL OR char_length(comment) <= 500");
            });

        builder.HasKey(record => record.Id).HasName("pk_market_agency_reports");

        // Serves the hourly cap, the latest reports of an agency and deleting them.
        builder.HasIndex(record => new { record.AgencyId, record.CreatedAt })
            .HasDatabaseName("ix_market_agency_reports_agency_id_created_at");

        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.AgencyId).HasColumnName("agency_id").HasColumnType("uuid");
        builder.Property(record => record.Reason).HasColumnName("reason").HasColumnType("integer");
        builder.Property(record => record.Comment).HasColumnName("comment").HasColumnType("text");
        builder.Property(record => record.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
    }
}
