using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedUpdateListingPatchTests
{
    [Fact]
    public void HasChanges_false_when_no_flags_set()
    {
        var patch = new UpdateListingPatch(1, false, null, false, null, false, null, false, null);
        Assert.False(patch.HasChanges);
    }

    [Fact]
    public void HasChanges_true_when_only_context_updated()
    {
        var patch = new UpdateListingPatch(1, true, null, false, null, false, null, false, null);
        Assert.True(patch.HasChanges);
    }

    [Fact]
    public void HasChanges_true_when_only_headline_updated()
    {
        var patch = new UpdateListingPatch(1, false, null, true, null, false, null, false, null);
        Assert.True(patch.HasChanges);
    }

    [Fact]
    public void HasChanges_true_when_only_price_updated()
    {
        var patch = new UpdateListingPatch(1, false, null, false, null, true, null, false, null);
        Assert.True(patch.HasChanges);
    }

    [Fact]
    public void HasChanges_true_when_only_available_from_date_updated()
    {
        var patch = new UpdateListingPatch(1, false, null, false, null, false, null, true, null);
        Assert.True(patch.HasChanges);
    }

    [Fact]
    public void HasChanges_true_when_only_contact_updated()
    {
        var patch = new UpdateListingPatch(1, false, null, false, null, false, null, false, null, UpdateContact: true);
        Assert.True(patch.HasChanges);
    }

    [Fact]
    public void HasChanges_true_when_all_flags_set()
    {
        var patch = new UpdateListingPatch(1, true, null, true, null, true, null, true, null, true, null);
        Assert.True(patch.HasChanges);
    }

    [Fact]
    public void Preserves_expected_version()
    {
        var patch = new UpdateListingPatch(42, false, null, false, null, false, null, false, null);
        Assert.Equal(42, patch.ExpectedVersion);
    }

    [Fact]
    public void Preserves_context_value()
    {
        var context = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        var patch = new UpdateListingPatch(1, true, context, false, null, false, null, false, null);
        Assert.Equal(TransactionIntent.Sell, patch.Context!.TransactionIntent);
        Assert.Equal(PublishingRole.Owner, patch.Context.PublishingRole);
    }

    [Fact]
    public void Preserves_headline_value()
    {
        var headline = new ListingHeadline("شقة للبيع في دمشق");
        var patch = new UpdateListingPatch(1, false, null, true, headline, false, null, false, null);
        Assert.Equal("شقة للبيع في دمشق", patch.Headline!.ToString());
    }

    [Fact]
    public void Preserves_price_value()
    {
        Currency.TryCreate("SYP", out var syp);
        var money = new Money(1_000_000m, syp!);
        var price = ListingPrice.Known(money);
        var patch = new UpdateListingPatch(1, false, null, false, null, true, price, false, null);
        Assert.Equal(1_000_000m, patch.Price!.Amount!.Value.Amount);
    }

    [Fact]
    public void Preserves_contact_options()
    {
        var contact = new ListingContactOptions(true, false);
        var patch = new UpdateListingPatch(1, false, null, false, null, false, null, false, null, true, contact);
        Assert.True(patch.Contact!.AllowCalls);
        Assert.False(patch.Contact.AllowWhatsApp);
    }

    [Fact]
    public void With_expression_overrides_single_flag()
    {
        var patch = new UpdateListingPatch(1, false, null, false, null, false, null, false, null);
        var modified = patch with { UpdateHeadline = true };
        Assert.False(patch.HasChanges);
        Assert.True(modified.HasChanges);
    }

    [Fact]
    public void ListingContactDetails_preserves_all_fields()
    {
        var phone = PhoneNumber.Create("+963944123456");
        var details = new ListingContactDetails(phone, true, false);
        Assert.Equal(phone, details.PhoneNumber);
        Assert.True(details.AllowCalls);
        Assert.False(details.AllowWhatsApp);
    }

    [Fact]
    public void GetListingContactErrors_NotFound_has_code()
    {
        var error = GetListingContactErrors.NotFound;
        Assert.Contains("not_found", error.Code);
    }

    [Fact]
    public void OwnedListingPage_preserves_pagination()
    {
        var page = new OwnedListingPage([], 2, 20, true, 41, new Dictionary<ListingStatus, int>(), new Dictionary<ListingStatus, int>());
        Assert.Empty(page.Items);
        Assert.Equal(2, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.True(page.HasMore);
    }

    [Fact]
    public void PublishedListingPage_preserves_pagination()
    {
        var page = new PublishedListingPage([], 1, 10, false);
        Assert.Empty(page.Items);
        Assert.Equal(1, page.Page);
        Assert.Equal(10, page.PageSize);
        Assert.False(page.HasMore);
    }
}
