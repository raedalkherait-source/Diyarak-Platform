using Diyarak.Market.Application.Reviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>A user who does not want emails about new reviews (ADR-0326). Deleting the account deletes the row.</summary>
internal sealed class MarketReviewEmailStopRecord
{
    public Guid UserId { get; set; }
}

internal sealed class MarketReviewEmailStopRecordConfiguration : IEntityTypeConfiguration<MarketReviewEmailStopRecord>
{
    public void Configure(EntityTypeBuilder<MarketReviewEmailStopRecord> builder)
    {
        builder.ToTable("review_email_stops", "market");
        builder.HasKey(record => record.UserId).HasName("pk_market_review_email_stops");
        builder.Property(record => record.UserId).HasColumnName("user_id").HasColumnType("uuid").ValueGeneratedNever();
    }
}

internal sealed class PostgreSqlReviewEmailStore(PlatformDbContext db) : IReviewEmailStore
{
    public Task<bool> AreStoppedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.MarketReviewEmailStops.AsNoTracking().AnyAsync(stop => stop.UserId == userId, cancellationToken);

    public Task SetStoppedAsync(Guid userId, bool stopped, CancellationToken cancellationToken = default) =>
        stopped
            ? db.Database.ExecuteSqlAsync($"INSERT INTO market.review_email_stops (user_id) VALUES ({userId}) ON CONFLICT (user_id) DO NOTHING", cancellationToken)
            : db.MarketReviewEmailStops.Where(stop => stop.UserId == userId).ExecuteDeleteAsync(cancellationToken);
}
