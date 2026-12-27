using Diyarak.Platform.Listing;
using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ListingDescriptionTests
{
    [Theory]
    [InlineData("  قريب من السوق \r\n", "قريب من السوق")]
    [InlineData("سطر\r\nآخر", "سطر\nآخر")]
    [InlineData("فقرة\n\nفقرة", "فقرة\n\nفقرة")]
    [InlineData("فقرة\n\n \n\t\n\nفقرة", "فقرة\n\nفقرة")]
    public void Paragraphs_stay_and_empty_lines_do_not_pile_up(string typed, string kept) =>
        Assert.Equal(kept, new ListingDescription(typed).Value);

    [Fact]
    public void Line_breaks_count_once_towards_the_length()
    {
        string text = string.Join("\r\n", Enumerable.Repeat("ش", 1500)) + "ش";
        Assert.Equal(ListingDescription.MaximumLength, new ListingDescription(text).Value.Length);
        Assert.Throws<ArgumentException>(() => new ListingDescription(text + "ش"));
        Assert.Throws<ArgumentException>(() => new ListingDescription(" \n "));
    }

    [Fact]
    public void A_listing_needs_none_and_can_lose_it_again()
    {
        var listing = new Listing(Guid.NewGuid(), Guid.NewGuid(), new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("شقة"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish(DateTimeOffset.UtcNow);
        Assert.Null(listing.Description);

        listing.SetDescription(new ListingDescription("مع مصعد"));
        Assert.Equal("مع مصعد", listing.Description!.Value);
        listing.SetDescription(null);
        Assert.Null(listing.Description);

        listing.Close(ListingClosureReason.Sold, DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => listing.SetDescription(new ListingDescription("متأخر")));
    }
}
