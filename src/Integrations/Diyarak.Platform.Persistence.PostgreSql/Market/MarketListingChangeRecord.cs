using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>What changed on a listing after publication and no moderator has looked at yet (ADR-0204).</summary>
internal sealed class MarketListingChangeRecord
{
    public Guid ListingId { get; set; }

    public int What { get; set; }

    public string? PreviousHeadline { get; set; }

    public DateTimeOffset FirstAt { get; set; }

    public DateTimeOffset LastAt { get; set; }
}

internal sealed class MarketListingChangeRecordConfiguration
    : IEntityTypeConfiguration<MarketListingChangeRecord>
{
    public void Configure(EntityTypeBuilder<MarketListingChangeRecord> builder)
    {
        builder.ToTable(
            "listing_changes",
            "market",
            tableBuilder => tableBuilder.HasCheckConstraint("ck_market_listing_changes_what", "what BETWEEN 1 AND 31"));
        builder.HasKey(record => record.ListingId).HasName("pk_market_listing_changes");
        builder.HasOne<MarketListingRecord>()
            .WithOne()
            .HasForeignKey<MarketListingChangeRecord>(record => record.ListingId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_market_listing_changes_listing");
        builder.HasIndex(record => record.FirstAt).HasDatabaseName("ix_market_listing_changes_first_at");
        builder.Property(record => record.ListingId).HasColumnName("listing_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.What).HasColumnName("what").HasColumnType("integer");
        builder.Property(record => record.PreviousHeadline).HasColumnName("previous_headline").HasColumnType("text");
        builder.Property(record => record.FirstAt).HasColumnName("first_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.LastAt).HasColumnName("last_at").HasColumnType("timestamp with time zone");
    }
}
