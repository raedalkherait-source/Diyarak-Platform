using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketContractorPhotoRecordConfiguration
    : IEntityTypeConfiguration<MarketContractorPhotoRecord>
{
    public void Configure(
        EntityTypeBuilder<MarketContractorPhotoRecord> builder)
    {
        builder.ToTable(
            "contractor_photos",
            "market",
            tableBuilder =>
            {
                // Saved positions are 0-29. A reorder parks photos at 30-59 for a moment inside its
                // transaction, so the unique position index never sees two photos swap (ADR-0099).
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractor_photos_position_range",
                    $"position >= 0 AND position < {PostgreSqlPhotoRepository.PositionLimitDuringReorder}");
                tableBuilder.HasCheckConstraint(
                    "ck_market_contractor_photos_size_range",
                    $"size_bytes > 0 AND size_bytes <= {ListingPhoto.MaximumSizeBytes}");
            });

        builder.HasKey(record => record.Id)
            .HasName("pk_market_contractor_photos");

        // Unique position per contractor: concurrent uploads cannot both take the same slot.
        builder.HasIndex(
                record => new
                {
                    record.ListingId,
                    record.Position,
                })
            .IsUnique()
            .HasDatabaseName("ux_market_contractor_photos_contractor_id_position");

        builder.HasIndex(record => record.StorageKey)
            .IsUnique()
            .HasDatabaseName("ux_market_contractor_photos_storage_key");

        builder.Property(record => record.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(record => record.ListingId)
            .HasColumnName("contractor_id")
            .HasColumnType("uuid");

        builder.Property(record => record.StorageKey)
            .HasColumnName("storage_key")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(record => record.Format)
            .HasColumnName("format")
            .HasColumnType("integer");

        builder.Property(record => record.SizeBytes)
            .HasColumnName("size_bytes")
            .HasColumnType("bigint");

        builder.Property(record => record.Position)
            .HasColumnName("position")
            .HasColumnType("integer");

        builder.Property(record => record.UploadedAt)
            .HasColumnName("uploaded_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(record => record.Fingerprint)
            .HasColumnName("fingerprint")
            .HasColumnType("bigint");

        // As for listings: all are read to find a copy (ADR-0313, ADR-0327).
        builder.HasIndex(record => new { record.Fingerprint, record.ListingId })
            .HasFilter("fingerprint IS NOT NULL")
            .HasDatabaseName("ix_market_contractor_photos_fingerprint");
    }
}
