using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketModeratorRecordConfiguration
    : IEntityTypeConfiguration<MarketModeratorRecord>
{
    public void Configure(EntityTypeBuilder<MarketModeratorRecord> builder)
    {
        // One row per account (ADR-0107). Deleting the account deletes the row in the same SaveChanges.
        builder.ToTable("moderators", "market");

        builder.HasKey(record => record.UserId).HasName("pk_market_moderators");

        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(record => record.AddedAt).HasColumnName("added_at").HasColumnType("timestamp with time zone");
        builder.Property(record => record.AddedByUserId).HasColumnName("added_by_user_id").HasColumnType("uuid");
    }
}
