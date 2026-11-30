using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingPriceTests
{
    [Fact]
    public void Known_zero_price_is_valid()
    {
        ListingPrice price = ListingPrice.Known(new Money(0m, Currency.Syp));
        Assert.Equal(0m, price.Amount!.Value.Amount);
        Assert.False(price.IsOnRequest);
    }

    [Fact]
    public void OnRequest_prices_are_equal()
    {
        Assert.Equal(ListingPrice.OnRequest(), ListingPrice.OnRequest());
    }

    [Fact]
    public void Different_amounts_are_not_equal()
    {
        ListingPrice a = ListingPrice.Known(new Money(100m, Currency.Usd));
        ListingPrice b = ListingPrice.Known(new Money(200m, Currency.Usd));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Different_currencies_are_not_equal()
    {
        ListingPrice a = ListingPrice.Known(new Money(100m, Currency.Usd));
        ListingPrice b = ListingPrice.Known(new Money(100m, Currency.Eur));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Known_vs_on_request_are_not_equal()
    {
        ListingPrice known = ListingPrice.Known(new Money(1m, Currency.Usd));
        ListingPrice onRequest = ListingPrice.OnRequest();
        Assert.NotEqual(known, onRequest);
    }

    [Fact]
    public void Known_price_with_syp_currency()
    {
        Money amount = new(50_000_000m, Currency.Syp);
        ListingPrice price = ListingPrice.Known(amount);
        Assert.Equal(Currency.Syp, price.Amount!.Value.Currency);
    }
}
