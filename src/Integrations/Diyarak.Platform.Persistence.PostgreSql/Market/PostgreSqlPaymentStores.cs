using Diyarak.Market.Application.Payments;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlPaymentOrderStore(PlatformDbContext context) : IPaymentOrderStore
{
    public Task<bool> TryAddAsync(PaymentOrder order, CancellationToken cancellationToken = default) =>
        context.TryInsertAsync(FromDomain(order), cancellationToken);

    public async Task<PaymentOrder?> FindAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        MarketPaymentOrderRecord? record = await context.MarketPaymentOrders.AsNoTracking()
            .SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<PaymentOrder>> ListByUserAsync(Guid userId, int take, CancellationToken cancellationToken = default)
    {
        List<MarketPaymentOrderRecord> records = await context.MarketPaymentOrders.AsNoTracking()
            .Where(order => order.UserId == userId)
            .OrderByDescending(order => order.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
        return [.. records.Select(ToDomain)];
    }

    public async Task<IReadOnlyList<PendingPaymentOrder>> ListPendingAsync(int take, CancellationToken cancellationToken = default)
    {
        var rows = await context.MarketPaymentOrders.AsNoTracking()
            .Where(order => order.Status == (int)PaymentOrderStatus.Pending)
            .OrderBy(order => order.CreatedAt)
            .Take(take)
            .Select(order => new
            {
                Order = order,
                ListingStatus = context.MarketListings
                    .Where(listing => listing.Id == order.ListingId)
                    .Select(listing => (int?)listing.Status)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new PendingPaymentOrder(ToDomain(row.Order), (ListingStatus?)row.ListingStatus))];
    }

    public Task<bool> HasPendingForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        context.MarketPaymentOrders.AnyAsync(order => order.ListingId == listingId && order.Status == (int)PaymentOrderStatus.Pending, cancellationToken);

    public async Task<bool> TrySaveDecisionAsync(PaymentOrder order, CancellationToken cancellationToken = default)
    {
        // Only a still-pending row is updated, so two administrators cannot both decide one order.
        int updated = await context.MarketPaymentOrders
            .Where(record => record.Id == order.Id && record.Status == (int)PaymentOrderStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(record => record.Status, (int)order.Status)
                    .SetProperty(record => record.DecisionNote, order.DecisionNote)
                    .SetProperty(record => record.DecidedAt, order.DecidedAt)
                    .SetProperty(record => record.DecidedBy, order.DecidedBy),
                cancellationToken);
        return updated == 1;
    }

    private static MarketPaymentOrderRecord FromDomain(PaymentOrder order) => new()
    {
        Id = order.Id,
        UserId = order.UserId,
        Product = (int)order.Product,
        ListingId = order.ListingId,
        Amount = order.Price.Amount,
        Currency = order.Price.Currency,
        Method = (int)order.Method,
        PayerReference = order.PayerReference,
        CreatedAt = order.CreatedAt,
        Status = (int)order.Status,
        DecisionNote = order.DecisionNote,
        DecidedAt = order.DecidedAt,
        DecidedBy = order.DecidedBy,
    };

    private static PaymentOrder ToDomain(MarketPaymentOrderRecord record) =>
        PaymentOrder.Restore(
            record.Id, record.UserId, (PaymentProduct)record.Product, record.ListingId, new PaymentPrice(record.Amount, record.Currency),
            (PaymentMethod)record.Method, record.PayerReference, record.CreatedAt, (PaymentOrderStatus)record.Status,
            record.DecisionNote, record.DecidedAt, record.DecidedBy);
}

internal sealed class PostgreSqlListingPromotionStore(PlatformDbContext context) : IListingPromotionStore
{
    public Task<DateTimeOffset?> FindActiveUntilAsync(Guid listingId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        context.MarketListingPromotions.AsNoTracking()
            .Where(promotion => promotion.ListingId == listingId && promotion.EndsAt > now)
            .MaxAsync(promotion => (DateTimeOffset?)promotion.EndsAt, cancellationToken);

    public async Task AddAsync(Guid listingId, Guid orderId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken = default)
    {
        var record = new MarketListingPromotionRecord { Id = Guid.NewGuid(), ListingId = listingId, OrderId = orderId, StartsAt = startsAt, EndsAt = endsAt };
        context.MarketListingPromotions.Add(record);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            context.Entry(record).State = EntityState.Detached;
        }
    }

    public async Task<TimeSpan> FindPassedAsync(Guid listingId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
    {
        var periods = await context.MarketListingPromotions.AsNoTracking()
            .Where(promotion => promotion.ListingId == listingId && promotion.StartsAt < to && promotion.EndsAt > from)
            .Select(promotion => new { promotion.StartsAt, promotion.EndsAt })
            .ToListAsync(cancellationToken);
        return TimeSpan.FromTicks(periods.Sum(period =>
            Math.Min(period.EndsAt.UtcTicks, to.UtcTicks) - Math.Max(period.StartsAt.UtcTicks, from.UtcTicks)));
    }

    public async Task GiveBackAsync(Guid listingId, TimeSpan time, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var latest = await context.MarketListingPromotions.AsNoTracking()
            .Where(promotion => promotion.ListingId == listingId)
            .OrderByDescending(promotion => promotion.EndsAt)
            .Select(promotion => new { promotion.Id, promotion.EndsAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null)
            return;

        DateTimeOffset endsAt = (latest.EndsAt > now ? latest.EndsAt : now) + time;
        await context.MarketListingPromotions
            .Where(promotion => promotion.Id == latest.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(promotion => promotion.EndsAt, endsAt), cancellationToken);
    }

    public async Task<IReadOnlyList<FeaturedPeriodEnd>> ListEndsAsync(Guid publisherUserId, DateTimeOffset from, DateTimeOffset to, int take, CancellationToken cancellationToken = default)
    {
        var rows = await context.MarketListings.AsNoTracking()
            .Where(listing => listing.PublisherUserId == publisherUserId && listing.Status == (int)ListingStatus.Published)
            .Where(listing => !context.MarketPaymentOrders.Any(order => order.ListingId == listing.Id && order.Status == (int)PaymentOrderStatus.Pending))
            .Select(listing => new
            {
                listing.Id,
                listing.Headline,
                EndsAt = context.MarketListingPromotions
                    .Where(promotion => promotion.ListingId == listing.Id)
                    .Max(promotion => (DateTimeOffset?)promotion.EndsAt),
            })
            .Where(row => row.EndsAt > from && row.EndsAt <= to)
            .OrderByDescending(row => row.EndsAt)
            .Take(take)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new FeaturedPeriodEnd(row.Id, row.Headline, row.EndsAt!.Value))];
    }
}
