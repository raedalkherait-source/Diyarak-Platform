using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>An account that waits to be opened with another address (ADR-0270).</summary>
internal sealed class EmailTransferRecord
{
    public Guid UserId { get; set; }

    public string NewEmail { get; set; } = string.Empty;

    public DateTimeOffset RequestedAt { get; set; }
}

internal sealed class EmailTransferRecordConfiguration : IEntityTypeConfiguration<EmailTransferRecord>
{
    public void Configure(EntityTypeBuilder<EmailTransferRecord> builder)
    {
        builder.ToTable("email_transfers", "identity");
        builder.HasKey(record => record.UserId).HasName("pk_email_transfers");
        builder.HasIndex(record => record.NewEmail).IsUnique().HasDatabaseName("ux_email_transfers_new_email");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.NewEmail).HasColumnName("new_email").HasColumnType("text").IsRequired();
        builder.Property(record => record.RequestedAt).HasColumnName("requested_at").HasColumnType("timestamp with time zone");
    }
}
