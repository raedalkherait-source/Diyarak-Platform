using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>An account that waits to be opened with another number (ADR-0270).</summary>
internal sealed class PhoneTransferRecord
{
    public Guid UserId { get; set; }

    public string NewPhoneNumber { get; set; } = string.Empty;

    public DateTimeOffset RequestedAt { get; set; }
}

internal sealed class PhoneTransferRecordConfiguration : IEntityTypeConfiguration<PhoneTransferRecord>
{
    public void Configure(EntityTypeBuilder<PhoneTransferRecord> builder)
    {
        builder.ToTable("phone_transfers", "identity");
        builder.HasKey(record => record.UserId).HasName("pk_phone_transfers");
        builder.HasIndex(record => record.NewPhoneNumber).IsUnique().HasDatabaseName("ux_phone_transfers_new_phone_number");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.NewPhoneNumber).HasColumnName("new_phone_number").HasColumnType("text").IsRequired();
        builder.Property(record => record.RequestedAt).HasColumnName("requested_at").HasColumnType("timestamp with time zone");
    }
}
