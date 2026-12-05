using Diyarak.Api.Market;
using Diyarak.Market.Application;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Listing;
using Microsoft.AspNetCore.Http;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class ExpandedPublicMarketListingEntityTagTests
{
    [Fact]
    public void Detail_tag_is_deterministic_for_same_input()
    {
        var projection = CreateProjection();
        string tag1 = PublicMarketListingEntityTag.Create(projection);
        string tag2 = PublicMarketListingEntityTag.Create(projection);
        Assert.Equal(tag1, tag2);
    }

    [Fact]
    public void Detail_tag_is_quoted()
    {
        var projection = CreateProjection();
        string tag = PublicMarketListingEntityTag.Create(projection);
        Assert.StartsWith("\"", tag);
        Assert.EndsWith("\"", tag);
    }

    [Fact]
    public void Detail_tag_changes_with_agency()
    {
        var projection = CreateProjection();
        var agency = Agency.Restore(Guid.NewGuid(), Guid.NewGuid(), 1, "Test Agency", null, null, "Damascus", AgencyVerificationStatus.Pending, null, null, null);

        string without = PublicMarketListingEntityTag.Create(projection);
        string with = PublicMarketListingEntityTag.Create(projection, agency);

        Assert.NotEqual(without, with);
    }

    [Fact]
    public void Detail_tag_throws_for_null_projection()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PublicMarketListingEntityTag.Create((PublishedListingProjection)null!));
    }

    [Fact]
    public void Collection_tag_changes_with_has_more()
    {
        var projection = CreateProjection();
        string withMore = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, true));
        string withoutMore = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, false));

        Assert.NotEqual(withMore, withoutMore);
    }

    [Fact]
    public void Collection_tag_changes_with_page_number()
    {
        var projection = CreateProjection();
        string page1 = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, false));
        string page2 = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 2, 20, false));

        Assert.NotEqual(page1, page2);
    }

    [Fact]
    public void Collection_tag_changes_with_page_size()
    {
        var projection = CreateProjection();
        string size20 = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, false));
        string size10 = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 10, false));

        Assert.NotEqual(size20, size10);
    }

    [Fact]
    public void Collection_tag_changes_with_featured_flag()
    {
        var projection = CreateProjection();
        var featured = projection with { IsFeatured = true };

        string normal = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, false));
        string feat = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([featured], 1, 20, false));

        Assert.NotEqual(normal, feat);
    }

    [Fact]
    public void Collection_tag_throws_for_null_page()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PublicMarketListingEntityTag.Create((PublishedListingPage)null!));
    }

    [Fact]
    public void Collection_tag_with_agency_map()
    {
        var projection = CreateProjection();
        var agency = Agency.Restore(Guid.NewGuid(), Guid.NewGuid(), 1, "Agency", null, null, "City", AgencyVerificationStatus.Pending, null, null, null);
        var agencyMap = new Dictionary<Guid, Agency>
        {
            [projection.Listing.PublisherUserId] = agency
        };

        string without = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, false));
        string with = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([projection], 1, 20, false), agencyMap);

        Assert.NotEqual(without, with);
    }

    [Fact]
    public void Empty_collection_is_deterministic()
    {
        string tag1 = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([], 1, 20, false));
        string tag2 = PublicMarketListingEntityTag.Create(
            new PublishedListingPage([], 1, 20, false));

        Assert.Equal(tag1, tag2);
    }

    [Fact]
    public void MatchesIfNoneMatch_throws_for_null_headers()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PublicMarketListingEntityTag.MatchesIfNoneMatch(null!, "\"tag\""));
    }

    [Fact]
    public void MatchesIfNoneMatch_throws_for_null_tag()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            PublicMarketListingEntityTag.MatchesIfNoneMatch(new HeaderDictionary(), null!));
    }

    [Fact]
    public void MatchesIfNoneMatch_weak_prefix_case_insensitive()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "w/\"TAG123\"" };
        Assert.True(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"TAG123\""));
    }

    [Fact]
    public void MatchesIfNoneMatch_whitespace_only_header_returns_false()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "   " };
        Assert.False(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"tag\""));
    }

    private static PublishedListingProjection CreateProjection()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Test"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish();

        var property = new MarketProperty(
            listing.SubjectReference.SubjectId,
            PropertyCategory.Apartment,
            new PropertyAddress(null, null, null, "Damascus"));

        return new PublishedListingProjection(listing, property);
    }
}
