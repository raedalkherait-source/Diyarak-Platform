using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingHeadlineTests
{
    [Fact]
    public void Constructor_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ListingHeadline(null!));
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("شقة حديثة", new ListingHeadline("شقة حديثة").ToString());
    }

    [Fact]
    public void Different_headlines_are_not_equal()
    {
        Assert.NotEqual(
            new ListingHeadline("First"),
            new ListingHeadline("Second"));
    }

    [Fact]
    public void Arabic_headline_preserves_text()
    {
        var headline = new ListingHeadline("فيلا للبيع في دمشق");
        Assert.Equal("فيلا للبيع في دمشق", headline.Value);
    }
}
