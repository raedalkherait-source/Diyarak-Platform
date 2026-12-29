using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>The unusual price that a moderator found right (ADR-0272). It counts only while the listing still has it.</summary>
internal sealed class MarketAcceptedPriceRecord
{
    public Guid ListingId { get; set; }

    public int TransactionIntent { get; set; }

    public string Currency { get; set; } = string.Empty;

    /// <summary>As moderators see it: rounded to two digits, and by the month for a rent.</summary>
    public decimal PricePerSquareMeter { get; set; }

    public DateTimeOffset AcceptedAt { get; set; }
}

internal sealed class MarketAcceptedPriceRecordConfiguration
    : IEntityTypeConfiguration<MarketAcceptedPriceRecord>
{
    public void Configure(EntityTypeBuilder<MarketAcceptedPriceRecord> builder)
    {
        builder.ToTable("accepted_prices", "market");
        builder.HasKey(record => record.ListingId).HasName("pk_market_accepted_prices");
        builder.HasOne<MarketListingRecord>()
            .WithOne()
            .HasForeignKey<MarketAcceptedPriceRecord>(record => record.ListingId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_market_accepted_prices_listing");
        builder.Property(record => record.ListingId).HasColumnName("listing_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.TransactionIntent).HasColumnName("transaction_intent").HasColumnType("integer");
        builder.Property(record => record.Currency).HasColumnName("currency").HasColumnType("text");
        builder.Property(record => record.PricePerSquareMeter).HasColumnName("price_per_square_meter").HasColumnType("numeric");
        builder.Property(record => record.AcceptedAt).HasColumnName("accepted_at").HasColumnType("timestamp with time zone");
    }
}
