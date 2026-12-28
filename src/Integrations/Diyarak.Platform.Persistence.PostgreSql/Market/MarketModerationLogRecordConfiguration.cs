using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketModerationLogRecordConfiguration
    : IEntityTypeConfiguration<MarketModerationLogRecord>
{
    public void Configure(EntityTypeBuilder<MarketModerationLogRecord> builder)
    {
        builder.ToTable(
            "moderation_log",
            "market",
            tableBuilder =>
            {
                // From the names themselves, so that a new one asks for a migration (ADR-0256).
                tableBuilder.HasCheckConstraint("ck_market_moderation_log_action", $"action BETWEEN 1 AND {(int)Enum.GetValues<ModerationLogAction>().Max()}");
                tableBuilder.HasCheckConstraint("ck_market_moderation_log_subject_type", $"subject_type BETWEEN 1 AND {(int)Enum.GetValues<ModerationLogSubject>().Max()}");
            });

        builder.HasKey(record => record.Id).HasName("pk_market_moderation_log");

        // The log page reads newest first.
        builder.HasIndex(record => new { record.OccurredAt, record.Id })
            .IsDescending(true, true)
            .HasDatabaseName("ix_market_moderation_log_occurred_at_id");

        // A listing's review page reads its own decisions, newest first (ADR-0091).
        builder.HasIndex(record => new { record.SubjectType, record.SubjectId, record.OccurredAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_market_moderation_log_subject");

        builder.Property(record => record.Id).HasColumnName("id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.ModeratorUserId).HasColumnName("moderator_user_id").HasColumnType("uuid");
        builder.Property(record => record.Action).HasColumnName("action").HasColumnType("integer");
        builder.Property(record => record.SubjectType).HasColumnName("subject_type").HasColumnType("integer");
        builder.Property(record => record.SubjectId).HasColumnName("subject_id").HasColumnType("uuid");
        builder.Property(record => record.Note).HasColumnName("note").HasColumnType("character varying(1000)").HasMaxLength(1000);
        builder.Property(record => record.Details).HasColumnName("details").HasColumnType("character varying(500)").HasMaxLength(500);
    }
}
