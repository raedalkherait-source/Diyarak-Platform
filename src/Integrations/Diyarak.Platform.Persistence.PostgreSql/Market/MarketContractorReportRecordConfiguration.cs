using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketContractorReportRecordConfiguration
    : IEntityTypeConfiguration<MarketContractorReportRecord>
{
    public void Configure(EntityTypeBuilder<MarketContractorReportRecord> builder)
    {
        // No foreign key, as for the other market tables (ADR-0064): the paths that delete a contractor
        // delete the reports too.
        builder.ToTable(
            "contractor_reports",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractor_reports_reason",
                    "reason BETWEEN 1 AND 5");
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractor_reports_comment_length",
                    "comment IS NULL OR char_length(comment) <= 500");
            });

        builder.HasKey(record => record.Id).HasName("pk_market_contractor_reports");

        // Serves the hourly cap, the latest reports of a contractor and deleting them.
        builder.HasIndex(record => new { record.ContractorId, record.CreatedAt })
            .HasDatabaseName("ix_market_contractor_reports_contractor_id_created_at");

        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.ContractorId).HasColumnName("contractor_id").HasColumnType("uuid");
        builder.Property(record => record.Reason).HasColumnName("reason").HasColumnType("integer");
        builder.Property(record => record.Comment).HasColumnName("comment").HasColumnType("text");
        builder.Property(record => record.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
    }
}
