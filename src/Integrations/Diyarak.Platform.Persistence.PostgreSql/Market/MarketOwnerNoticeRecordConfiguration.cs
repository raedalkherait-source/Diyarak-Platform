using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketOwnerNoticeRecordConfiguration
    : IEntityTypeConfiguration<MarketOwnerNoticeRecord>
{
    public void Configure(EntityTypeBuilder<MarketOwnerNoticeRecord> builder)
    {
        builder.ToTable(
            "owner_notices",
            "market",
            tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("ck_market_owner_notices_kind", $"kind BETWEEN 1 AND {(int)Enum.GetValues<OwnerNoticeKind>().Max()}");
                tableBuilder.HasCheckConstraint(
                    "ck_market_owner_notices_outcome",
                    "(outcome IS NULL) = (processed_at IS NULL) AND (outcome IS NULL OR outcome BETWEEN 1 AND 4)");
            });

        builder.HasKey(record => record.Id).HasName("pk_market_owner_notices");

        // At most one waiting notice per listing, agency, package or payment order: a new decision
        // merges into it (ADR-0094, ADR-0096, ADR-0115).
        builder.HasIndex(record => record.SubjectId)
            .IsUnique()
            .HasFilter("processed_at IS NULL")
            .HasDatabaseName("ux_market_owner_notices_waiting_subject_id");

        // The worker reads waiting notices oldest first.
        builder.HasIndex(record => record.RecordedAt)
            .HasFilter("processed_at IS NULL")
            .HasDatabaseName("ix_market_owner_notices_waiting_recorded_at");

        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.SubjectId).HasColumnName("subject_id").HasColumnType("uuid");

        // A decision and the worker can touch the same waiting row: each update checks it is still
        // the notice that was read, so neither overwrites the other.
        builder.Property(record => record.Kind).HasColumnName("kind").HasColumnType("integer").IsConcurrencyToken();
        builder.Property(record => record.RecordedAt).HasColumnName("recorded_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Property(record => record.Outcome).HasColumnName("outcome").HasColumnType("integer");
    }
}
