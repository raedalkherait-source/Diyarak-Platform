using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>An account that may publish nothing (ADR-0310). Deleting the account deletes the row.</summary>
internal sealed class MarketPublishingStopRecord
{
    public Guid UserId { get; set; }

    public DateTimeOffset StoppedAt { get; set; }

    public string Reason { get; set; } = string.Empty;

    /// <summary>The numbers that the account had then, as <c>market.number_key</c> gives them (ADR-0311).</summary>
    public string[] NumberKeys { get; set; } = [];

    /// <summary>How the photos of its listings looked then (ADR-0313).</summary>
    public long[] PhotoFingerprints { get; set; } = [];
}

internal sealed class MarketPublishingStopRecordConfiguration
    : IEntityTypeConfiguration<MarketPublishingStopRecord>
{
    public void Configure(EntityTypeBuilder<MarketPublishingStopRecord> builder)
    {
        builder.ToTable("publishing_stops", "market");
        builder.HasKey(record => record.UserId).HasName("pk_market_publishing_stops");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.StoppedAt).HasColumnName("stopped_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.Reason).HasColumnName("reason").HasMaxLength(StopPublishingUseCase.MaximumReasonLength);
        builder.Property(record => record.NumberKeys).HasColumnName("number_keys").HasColumnType("text[]").HasDefaultValueSql("'{}'");
        builder.Property(record => record.PhotoFingerprints).HasColumnName("photo_fingerprints").HasColumnType("bigint[]").HasDefaultValueSql("'{}'");
    }
}
