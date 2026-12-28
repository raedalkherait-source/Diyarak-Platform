using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class RentPeriodTests
{
    private static readonly Money Amount = new(300, Currency.Create("USD"));

    [Fact]
    public void A_rent_keeps_its_period_and_a_sale_has_none()
    {
        var listing = new Listing(Guid.NewGuid(), Guid.NewGuid(), new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetPrice(ListingPrice.Known(Amount, RentPeriod.Year));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Rent));
        Assert.Equal(RentPeriod.Year, listing.Price!.RentPeriod);

        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        Assert.Equal(ListingPrice.Known(Amount), listing.Price);

        listing.SetPrice(ListingPrice.Known(Amount, RentPeriod.Month));
        Assert.Null(listing.Price!.RentPeriod);
    }

    [Fact]
    public void A_negotiable_rent_stays_negotiable_as_a_sale()
    {
        var listing = new Listing(Guid.NewGuid(), Guid.NewGuid(), new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetPrice(ListingPrice.Known(Amount, RentPeriod.Year, isNegotiable: true));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        Assert.Equal(ListingPrice.Known(Amount, isNegotiable: true), listing.Price);
        Assert.NotEqual(ListingPrice.Known(Amount), listing.Price);
        Assert.False(ListingPrice.OnRequest().IsNegotiable);
    }

    [Fact]
    public void The_period_makes_two_prices_different()
    {
        Assert.NotEqual(ListingPrice.Known(Amount, RentPeriod.Month), ListingPrice.Known(Amount, RentPeriod.Year));
        Assert.Throws<ArgumentOutOfRangeException>(() => ListingPrice.Known(Amount, (RentPeriod)9));
    }
}
