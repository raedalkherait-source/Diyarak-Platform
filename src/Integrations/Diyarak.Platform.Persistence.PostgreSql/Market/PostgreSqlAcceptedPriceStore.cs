using Diyarak.Market.Application.PriceReports;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlAcceptedPriceStore(PlatformDbContext context) : IAcceptedPriceStore
{
    public async Task<bool> AcceptAsync(Guid listingId, AcceptedPrice price, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO market.accepted_prices (listing_id, transaction_intent, currency, price_per_square_meter, accepted_at)
            SELECT id, {(int)price.TransactionIntent}, {price.Currency.Code}, {price.PricePerSquareMeter}, {at}
            FROM market.listings
            WHERE id = {listingId}
            ON CONFLICT (listing_id) DO UPDATE
            SET transaction_intent = EXCLUDED.transaction_intent,
                currency = EXCLUDED.currency,
                price_per_square_meter = EXCLUDED.price_per_square_meter,
                accepted_at = EXCLUDED.accepted_at
            """,
            cancellationToken) > 0;
}
