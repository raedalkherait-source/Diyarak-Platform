using Diyarak.Api.Market;
using Diyarak.Market.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Diyarak.Api.Tests;

/// <summary>The order chosen on the search page (ADR-0211).</summary>
public sealed class SearchOrderTests
{
    [Theory]
    [InlineData("price_asc", PublishedListingOrder.PriceAscending)]
    [InlineData("price_desc", PublishedListingOrder.PriceDescending)]
    [InlineData("area_desc", PublishedListingOrder.LargestArea)]
    [InlineData("meter_price_asc", PublishedListingOrder.SquareMeterPriceAscending)]
    public void The_chosen_order_reaches_the_search(string sort, PublishedListingOrder order)
    {
        Assert.True(Parse(sort, out PublishedListingSearchCriteria? criteria));
        Assert.Equal(new PublishedListingSearchCriteria { Order = order }, criteria);
    }

    [Fact]
    public void The_newest_first_is_the_order_without_a_choice()
    {
        Assert.True(Parse("newest", out PublishedListingSearchCriteria? criteria));
        Assert.Null(criteria);
    }

    [Theory]
    [InlineData("")]
    [InlineData("PRICE_ASC")]
    [InlineData("1")]
    public void An_unknown_order_is_refused(string sort) => Assert.False(Parse(sort, out _));

    [Fact]
    public void Two_orders_are_refused() => Assert.False(Parse(new StringValues(["newest", "price_asc"]), out _));

    [Theory]
    [InlineData("only", PublishedFeaturedListings.Only)]
    [InlineData("mixed", PublishedFeaturedListings.Mixed)]
    public void The_place_of_featured_listings_reaches_the_search(string featured, PublishedFeaturedListings place)
    {
        Assert.True(Parse("newest", out PublishedListingSearchCriteria? criteria, featured));
        Assert.Equal(new PublishedListingSearchCriteria { Featured = place }, criteria);
    }

    [Theory]
    [InlineData("")]
    [InlineData("none")]
    [InlineData("Only")]
    public void An_unknown_place_of_featured_listings_is_refused(string featured) =>
        Assert.False(Parse("newest", out _, featured));

    [Fact]
    public void A_saved_search_has_no_order() =>
        Assert.Equal("governorate=Damascus", MarketSavedSearchEndpointRouteBuilderExtensions.Canonicalize("governorate=Damascus&sort=price_asc"));

    private static bool Parse(StringValues sort, out PublishedListingSearchCriteria? criteria, string? featured = null) =>
        PublicMarketListingEndpointRouteBuilderExtensions.TryParseSearchCriteria(
            new QueryCollection(featured is null
                ? new Dictionary<string, StringValues> { ["sort"] = sort }
                : new Dictionary<string, StringValues> { ["sort"] = sort, ["featured"] = featured }),
            out criteria);
}
