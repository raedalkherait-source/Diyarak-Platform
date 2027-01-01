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

/// <summary>A listing that a stop took down, and how it looked then (ADR-0321).</summary>
internal sealed class MarketStoppedListingRecord
{
    public Guid ListingId { get; set; }

    public Guid UserId { get; set; }

    public bool WasPaused { get; set; }

    /// <summary>As <c>market.listing_content</c> gives it.</summary>
    public string Content { get; set; } = string.Empty;
}

internal sealed class MarketStoppedListingRecordConfiguration
    : IEntityTypeConfiguration<MarketStoppedListingRecord>
{
    public void Configure(EntityTypeBuilder<MarketStoppedListingRecord> builder)
    {
        builder.ToTable("stopped_listings", "market");
        builder.HasKey(record => record.ListingId).HasName("pk_market_stopped_listings");
        builder.HasIndex(record => record.UserId).HasDatabaseName("ix_market_stopped_listings_user_id");
        builder.HasOne<MarketListingRecord>().WithMany().HasForeignKey(record => record.ListingId)
            .HasConstraintName("fk_market_stopped_listings_listing").OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MarketPublishingStopRecord>().WithMany().HasForeignKey(record => record.UserId)
            .HasConstraintName("fk_market_stopped_listings_stop").OnDelete(DeleteBehavior.Cascade);
        builder.Property(record => record.ListingId).HasColumnName("listing_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid");
        builder.Property(record => record.WasPaused).HasColumnName("was_paused").HasColumnType("boolean");
        builder.Property(record => record.Content).HasColumnName("content").HasColumnType("character varying(32)").HasMaxLength(32);
    }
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
