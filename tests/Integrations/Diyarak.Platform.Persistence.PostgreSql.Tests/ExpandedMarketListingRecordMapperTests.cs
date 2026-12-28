using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class ExpandedMarketListingRecordMapperTests
{
    private static MarketListing CreatePublishedListing()
    {
        MarketListing listing = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));

        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Test listing"));
        listing.SetPrice(ListingPrice.Known(new Money(100_000m, Currency.Create("SYP"))));
        listing.Publish(DateTimeOffset.UtcNow);
        return listing;
    }

    [Fact]
    public void Round_trip_preserves_paused_listing()
    {
        MarketListing original = CreatePublishedListing();
        original.Pause();

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(ListingStatus.Paused, restored.Status);
    }

    [Fact]
    public void Round_trip_preserves_suspended_listing_with_moderation_note()
    {
        MarketListing original = CreatePublishedListing();
        original.Suspend("Violation of terms");

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(ListingStatus.Suspended, restored.Status);
        Assert.Equal("Violation of terms", restored.ModerationNote);
    }

    [Fact]
    public void Round_trip_preserves_closed_listing()
    {
        MarketListing original = CreatePublishedListing();
        original.Close(ListingClosureReason.Sold);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(ListingStatus.Closed, restored.Status);
        Assert.Equal(ListingClosureReason.Sold, restored.ClosureReason);
    }

    [Fact]
    public void Round_trip_preserves_contact_options()
    {
        MarketListing listing = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));

        listing.SetContact(new ListingContactOptions(true, false));

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.True(restored.Contact!.AllowCalls);
        Assert.False(restored.Contact.AllowWhatsApp);
    }

    [Fact]
    public void Round_trip_preserves_SYP_currency()
    {
        MarketListing original = CreatePublishedListing();
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);

        Assert.Equal("SYP", record.PriceCurrency);
        Assert.Equal(100_000m, record.PriceAmount);
        Assert.False(record.PriceIsOnRequest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Round_trip_preserves_whether_the_price_is_negotiable(bool isNegotiable)
    {
        MarketListing original = CreatePublishedListing();
        original.SetPrice(ListingPrice.Known(new Money(300m, Currency.Create("USD")), RentPeriod.Month, isNegotiable));

        MarketListing restored = MarketListingRecordMapper.ToDomain(MarketListingRecordMapper.FromDomain(original));

        Assert.Equal(original.Price, restored.Price);
    }

    [Fact]
    public void FromDomain_preserves_first_published_at()
    {
        MarketListing original = CreatePublishedListing();
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);

        Assert.NotNull(record.FirstPublishedAt);
        Assert.Equal(original.PublishedAt, record.FirstPublishedAt);
    }

    [Fact]
    public void ToDomain_rejects_suspended_without_moderation_note()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.Status = (int)ListingStatus.Suspended;
        record.ModerationNote = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void Round_trip_preserves_a_review_request()
    {
        MarketListing original = CreatePublishedListing();
        original.Suspend("Violation of terms");
        var requestedAt = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        original.RequestReview(requestedAt);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(requestedAt, record.ReviewRequestedAt);
        Assert.Equal(requestedAt, restored.ReviewRequestedAt);
    }

    [Fact]
    public void ToDomain_rejects_a_review_request_on_a_listing_that_is_not_suspended()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.ReviewRequestedAt = DateTimeOffset.UtcNow;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_non_suspended_with_moderation_note()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.ModerationNote = "should not be here";

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_closed_without_closure_reason()
    {
        MarketListing original = CreatePublishedListing();
        original.Close(ListingClosureReason.Sold);
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(original);
        record.ClosureReason = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_non_closed_with_closure_reason()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.ClosureReason = (int)ListingClosureReason.Sold;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_partial_contact_options()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.ContactAllowCalls = true;
        record.ContactAllowWhatsApp = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_partial_context()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.TransactionIntent = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_draft_with_published_at()
    {
        MarketListing draft = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(draft);
        record.FirstPublishedAt = DateTimeOffset.UtcNow;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_on_request_price_with_amount()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.PriceIsOnRequest = true;
        record.PriceAmount = 500m;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_known_price_without_currency()
    {
        MarketListingRecord record = MarketListingRecordMapper.FromDomain(CreatePublishedListing());
        record.PriceCurrency = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketListingRecordMapper.ToDomain(record));
    }
}
