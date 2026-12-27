using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>A day on which moderators were reminded (ADR-0207). Only the last one is kept.</summary>
internal sealed class MarketModeratorReminderRecord
{
    public DateOnly Day { get; set; }
}

internal sealed class MarketModeratorReminderRecordConfiguration
    : IEntityTypeConfiguration<MarketModeratorReminderRecord>
{
    public void Configure(EntityTypeBuilder<MarketModeratorReminderRecord> builder)
    {
        builder.ToTable("moderator_reminders", "market");
        builder.HasKey(record => record.Day).HasName("pk_market_moderator_reminders");
        builder.Property(record => record.Day).HasColumnName("day").HasColumnType("date").ValueGeneratedNever();
    }
}
