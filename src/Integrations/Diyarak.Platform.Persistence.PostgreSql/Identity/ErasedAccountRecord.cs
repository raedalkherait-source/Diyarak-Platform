using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>
/// The random identifier of a deleted account and nothing else about it, so that the account can be
/// deleted again when a restored backup brings it back (ADR-0164). <c>deploy/backup/backup.sh</c> copies
/// these rows, so the names here must match the script.
/// </summary>
internal sealed class ErasedAccountRecord
{
    public Guid UserId { get; set; }
}

internal sealed class ErasedAccountRecordConfiguration : IEntityTypeConfiguration<ErasedAccountRecord>
{
    public void Configure(EntityTypeBuilder<ErasedAccountRecord> builder)
    {
        builder.ToTable("erased_accounts", "identity");
        builder.HasKey(record => record.UserId).HasName("pk_erased_accounts");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
    }
}
