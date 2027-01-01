using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// The newest good backup of a kind (ADR-0119). Written by <c>deploy/backup/backup.sh</c>, so the names
/// here must match the script.
/// </summary>
internal sealed class MarketBackupStateRecord
{
    public const string Database = "db";
    public const string Photos = "media";
    public const string Outside = "offsite";

    /// <summary>A dump was restored to try it (ADR-0308).</summary>
    public const string Verified = "verify";

    /// <summary>Written by <c>deploy/backup/record-update.sh</c> (ADR-0304).</summary>
    public const string Update = "update";

    /// <summary>Written by the API when the monitor outside the server asks (ADR-0305).</summary>
    public const string Monitor = "monitor";

    public string Kind { get; set; } = string.Empty;

    public DateTimeOffset SucceededAt { get; set; }

    public DateTimeOffset DueAt { get; set; }
}

internal sealed class MarketBackupStateRecordConfiguration : IEntityTypeConfiguration<MarketBackupStateRecord>
{
    public void Configure(EntityTypeBuilder<MarketBackupStateRecord> builder)
    {
        builder.ToTable("backup_states", "market");
        builder.HasKey(record => record.Kind).HasName("pk_market_backup_states");
        builder.Property(record => record.Kind).HasColumnName("kind").HasColumnType("text");
        builder.Property(record => record.SucceededAt).HasColumnName("succeeded_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.DueAt).HasColumnName("due_at").HasColumnType("timestamp with time zone");
    }
}
