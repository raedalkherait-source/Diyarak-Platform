using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>A photo file that must be deleted from the storage (ADR-0116).</summary>
internal sealed class MarketPhotoFileDeletionRecord
{
    public string StorageKey { get; set; } = string.Empty;

    public DateTimeOffset QueuedAt { get; set; }
}

internal sealed class MarketPhotoFileDeletionRecordConfiguration
    : IEntityTypeConfiguration<MarketPhotoFileDeletionRecord>
{
    public void Configure(EntityTypeBuilder<MarketPhotoFileDeletionRecord> builder)
    {
        builder.ToTable("photo_file_deletions", "market");
        builder.HasKey(record => record.StorageKey).HasName("pk_market_photo_file_deletions");
        builder.Property(record => record.StorageKey).HasColumnName("storage_key").HasColumnType("text");
        builder.Property(record => record.QueuedAt).HasColumnName("queued_at").HasColumnType("timestamp with time zone");
    }
}
