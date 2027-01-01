using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// A row of the view <c>market.reused_numbers</c> (ADR-0311): an account whose number a stopped account had, and
/// of which moderators have not said that it is somebody else. The migration has its definition.
/// </summary>
internal sealed class MarketReusedNumberRecord
{
    public Guid UserId { get; set; }

    public Guid StoppedUserId { get; set; }

    public string NumberKey { get; set; } = string.Empty;
}

internal sealed class MarketReusedNumberRecordConfiguration : IEntityTypeConfiguration<MarketReusedNumberRecord>
{
    public void Configure(EntityTypeBuilder<MarketReusedNumberRecord> builder)
    {
        builder.ToView("reused_numbers", "market");
        builder.HasNoKey();
        builder.Property(record => record.UserId).HasColumnName("user_id");
        builder.Property(record => record.StoppedUserId).HasColumnName("stopped_user_id");
        builder.Property(record => record.NumberKey).HasColumnName("number_key");
    }
}

/// <summary>Moderators said that whoever has this number is not the one who was stopped (ADR-0311).</summary>
internal sealed class MarketClearedNumberRecord
{
    public Guid UserId { get; set; }

    public string NumberKey { get; set; } = string.Empty;

    public DateTimeOffset ClearedAt { get; set; }
}

internal sealed class MarketClearedNumberRecordConfiguration : IEntityTypeConfiguration<MarketClearedNumberRecord>
{
    public void Configure(EntityTypeBuilder<MarketClearedNumberRecord> builder)
    {
        builder.ToTable("cleared_numbers", "market");
        builder.HasKey(record => new { record.UserId, record.NumberKey }).HasName("pk_market_cleared_numbers");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.NumberKey).HasColumnName("number_key").HasMaxLength(9);
        builder.Property(record => record.ClearedAt).HasColumnName("cleared_at").HasColumnType("timestamp with time zone");
    }
}
