using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>The number that a user typed for visitors to contact them (ADR-0290).</summary>
internal sealed class MarketContactPhoneRecord
{
    public Guid UserId { get; set; }

    public string PhoneNumber { get; set; } = string.Empty;
}

internal sealed class MarketContactPhoneRecordConfiguration : IEntityTypeConfiguration<MarketContactPhoneRecord>
{
    public void Configure(EntityTypeBuilder<MarketContactPhoneRecord> builder)
    {
        builder.ToTable("contact_phones", "market");
        builder.HasKey(record => record.UserId).HasName("pk_contact_phones");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.PhoneNumber).HasColumnName("phone_number").HasColumnType("text").IsRequired();
    }
}
