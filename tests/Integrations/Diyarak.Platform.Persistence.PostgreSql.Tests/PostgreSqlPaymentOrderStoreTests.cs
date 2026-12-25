using Diyarak.Market.Application.Payments;
using Diyarak.Market.Listing;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlPaymentOrderStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Pending_orders_come_oldest_first_with_the_status_of_their_listing()
    {
        DbContextOptions<PlatformDbContext> options = new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        Guid paused = Guid.NewGuid();
        Guid gone = Guid.NewGuid();
        Guid decided = Guid.NewGuid();

        await using (var context = new PlatformDbContext(options))
        {
            context.MarketListings.Add(new MarketListingRecord { Id = paused, PublisherUserId = Guid.NewGuid(), SubjectId = Guid.NewGuid(), SubjectType = "Property", Status = (int)ListingStatus.Paused, Version = 1 });
            context.MarketPaymentOrders.AddRange(
                Order(gone, PaymentOrderStatus.Pending, Now),
                Order(paused, PaymentOrderStatus.Pending, Now.AddHours(-1)),
                Order(decided, PaymentOrderStatus.Paid, Now.AddHours(-2)));
            await context.SaveChangesAsync();
        }

        await using (var context = new PlatformDbContext(options))
        {
            var store = new PostgreSqlPaymentOrderStore(context);
            Assert.Equal(
                [(paused, ListingStatus.Paused), (gone, (ListingStatus?)null)],
                (await store.ListPendingAsync(10)).Select(item => (item.Order.ListingId, item.ListingStatus)));
            Assert.Equal(paused, Assert.Single(await store.ListPendingAsync(1)).Order.ListingId);
        }
    }

    private static MarketPaymentOrderRecord Order(Guid listingId, PaymentOrderStatus status, DateTimeOffset createdAt) => new()
    {
        Id = Guid.NewGuid(),
        UserId = Guid.NewGuid(),
        Product = 1,
        ListingId = listingId,
        Amount = 50000,
        Currency = "SYP",
        Method = 1,
        PayerReference = "TXN-1",
        CreatedAt = createdAt,
        Status = (int)status,
        DecidedAt = status == PaymentOrderStatus.Pending ? null : createdAt,
    };
}
