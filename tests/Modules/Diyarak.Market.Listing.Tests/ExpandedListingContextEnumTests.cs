using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingContextEnumTests
{
    [Fact]
    public void ListingContext_owner_sell()
    {
        var ctx = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        Assert.Equal(PublishingRole.Owner, ctx.PublishingRole);
        Assert.Equal(TransactionIntent.Sell, ctx.TransactionIntent);
    }

    [Fact]
    public void ListingContext_tenant_rent()
    {
        var ctx = new ListingContext(PublishingRole.Tenant, TransactionIntent.Rent);
        Assert.Equal(PublishingRole.Tenant, ctx.PublishingRole);
        Assert.Equal(TransactionIntent.Rent, ctx.TransactionIntent);
    }

    [Fact]
    public void ListingContext_agent_rent_limited()
    {
        var ctx = new ListingContext(PublishingRole.ProfessionalOrAgent, TransactionIntent.RentForLimitedPeriod);
        Assert.Equal(PublishingRole.ProfessionalOrAgent, ctx.PublishingRole);
        Assert.Equal(TransactionIntent.RentForLimitedPeriod, ctx.TransactionIntent);
    }

    [Fact]
    public void ListingContext_rejects_undefined_publishing_role()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ListingContext((PublishingRole)99, TransactionIntent.Sell));
    }

    [Fact]
    public void ListingContext_rejects_undefined_transaction_intent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ListingContext(PublishingRole.Owner, (TransactionIntent)99));
    }

    [Fact]
    public void ListingContext_rejects_zero_publishing_role()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ListingContext((PublishingRole)0, TransactionIntent.Sell));
    }

    [Fact]
    public void ListingContext_rejects_zero_transaction_intent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ListingContext(PublishingRole.Owner, (TransactionIntent)0));
    }

    [Fact]
    public void ListingContext_equality_same_values()
    {
        var a = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        var b = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ListingContext_inequality_different_role()
    {
        var a = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        var b = new ListingContext(PublishingRole.Tenant, TransactionIntent.Sell);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ListingContext_inequality_different_intent()
    {
        var a = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        var b = new ListingContext(PublishingRole.Owner, TransactionIntent.Rent);
        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData(PublishingRole.Owner, 1)]
    [InlineData(PublishingRole.Tenant, 2)]
    [InlineData(PublishingRole.ProfessionalOrAgent, 3)]
    public void PublishingRole_values(PublishingRole role, int expected)
    {
        Assert.Equal(expected, (int)role);
    }

    [Fact]
    public void PublishingRole_has_exactly_3_members()
    {
        Assert.Equal(3, Enum.GetValues<PublishingRole>().Length);
    }

    [Theory]
    [InlineData(TransactionIntent.Rent, 1)]
    [InlineData(TransactionIntent.Sell, 2)]
    [InlineData(TransactionIntent.RentForLimitedPeriod, 3)]
    public void TransactionIntent_values(TransactionIntent intent, int expected)
    {
        Assert.Equal(expected, (int)intent);
    }

    [Fact]
    public void TransactionIntent_has_exactly_3_members()
    {
        Assert.Equal(3, Enum.GetValues<TransactionIntent>().Length);
    }

    [Theory]
    [InlineData(ListingStatus.Draft, 1)]
    [InlineData(ListingStatus.Published, 2)]
    [InlineData(ListingStatus.Paused, 3)]
    [InlineData(ListingStatus.Closed, 4)]
    [InlineData(ListingStatus.Suspended, 5)]
    [InlineData(ListingStatus.PendingReview, 6)]
    public void ListingStatus_values(ListingStatus status, int expected)
    {
        Assert.Equal(expected, (int)status);
    }

    [Fact]
    public void ListingStatus_has_exactly_6_members()
    {
        Assert.Equal(6, Enum.GetValues<ListingStatus>().Length);
    }

    [Theory]
    [InlineData(ListingClosureReason.Sold, 1)]
    [InlineData(ListingClosureReason.Rented, 2)]
    [InlineData(ListingClosureReason.Withdrawn, 3)]
    public void ListingClosureReason_values(ListingClosureReason reason, int expected)
    {
        Assert.Equal(expected, (int)reason);
    }

    [Fact]
    public void ListingClosureReason_has_exactly_3_members()
    {
        Assert.Equal(3, Enum.GetValues<ListingClosureReason>().Length);
    }

    [Fact]
    public void MarketListingSubjectTypes_property_constant()
    {
        Assert.Equal("market.property", MarketListingSubjectTypes.Property);
    }

    [Theory]
    [InlineData(ListingPhotoFormat.Jpeg, "image/jpeg")]
    [InlineData(ListingPhotoFormat.Png, "image/png")]
    [InlineData(ListingPhotoFormat.Webp, "image/webp")]
    public void ListingPhotoFormat_content_type(ListingPhotoFormat format, string expected)
    {
        Assert.Equal(expected, format.ToContentType());
    }

    [Theory]
    [InlineData(ListingPhotoFormat.Jpeg, "jpg")]
    [InlineData(ListingPhotoFormat.Png, "png")]
    [InlineData(ListingPhotoFormat.Webp, "webp")]
    public void ListingPhotoFormat_file_extension(ListingPhotoFormat format, string expected)
    {
        Assert.Equal(expected, format.ToFileExtension());
    }

    [Fact]
    public void ListingPhotoFormat_has_exactly_3_members()
    {
        Assert.Equal(3, Enum.GetValues<ListingPhotoFormat>().Length);
    }

    [Fact]
    public void ListingPhotoFormat_undefined_content_type_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((ListingPhotoFormat)99).ToContentType());
    }

    [Fact]
    public void ListingPhotoFormat_undefined_extension_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((ListingPhotoFormat)99).ToFileExtension());
    }

    [Fact]
    public void All_publishing_roles_create_valid_context()
    {
        foreach (PublishingRole role in Enum.GetValues<PublishingRole>())
        {
            var ctx = new ListingContext(role, TransactionIntent.Sell);
            Assert.Equal(role, ctx.PublishingRole);
        }
    }

    [Fact]
    public void All_transaction_intents_create_valid_context()
    {
        foreach (TransactionIntent intent in Enum.GetValues<TransactionIntent>())
        {
            var ctx = new ListingContext(PublishingRole.Owner, intent);
            Assert.Equal(intent, ctx.TransactionIntent);
        }
    }
}
