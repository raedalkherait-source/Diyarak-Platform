using Diyarak.Market.Application.Payments;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedPaymentOrderTests
{
    private static readonly PaymentPrice SamplePrice = new(50_000m, "SYP");
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static PaymentOrder CreatePending() =>
        PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days,
            Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, "TXN-12345", Now);

    [Fact]
    public void Restore_roundtrip_preserves_all_fields()
    {
        Guid id = Guid.NewGuid(), userId = Guid.NewGuid(), listingId = Guid.NewGuid(), decidedBy = Guid.NewGuid();
        var decidedAt = Now.AddHours(2);
        var order = PaymentOrder.Restore(id, userId, PaymentProduct.FeaturedListing30Days, listingId,
            SamplePrice, PaymentMethod.MtnCash, "REF-999", Now, PaymentOrderStatus.Paid, "OK", decidedAt, decidedBy);

        Assert.Equal(id, order.Id);
        Assert.Equal(userId, order.UserId);
        Assert.Equal(PaymentProduct.FeaturedListing30Days, order.Product);
        Assert.Equal(listingId, order.ListingId);
        Assert.Equal(PaymentMethod.MtnCash, order.Method);
        Assert.Equal("REF-999", order.PayerReference);
        Assert.Equal(PaymentOrderStatus.Paid, order.Status);
        Assert.Equal("OK", order.DecisionNote);
        Assert.Equal(decidedAt, order.DecidedAt);
        Assert.Equal(decidedBy, order.DecidedBy);
    }

    [Fact]
    public void Restore_rejected_with_note()
    {
        var order = PaymentOrder.Restore(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days,
            Guid.NewGuid(), SamplePrice, PaymentMethod.SyriatelCash, "REF", Now,
            PaymentOrderStatus.Rejected, "Invalid transfer ref", Now.AddHours(1), Guid.NewGuid());

        Assert.Equal(PaymentOrderStatus.Rejected, order.Status);
        Assert.Equal("Invalid transfer ref", order.DecisionNote);
    }

    [Fact]
    public void Reject_trims_note()
    {
        var order = CreatePending();
        order.Reject(Guid.NewGuid(), "  spaced note  ", Now);
        Assert.Equal("spaced note", order.DecisionNote);
    }

    [Fact]
    public void Reject_accepts_boundary_note_length()
    {
        var order = CreatePending();
        string maxNote = new('X', PaymentOrder.MaximumNoteLength);
        order.Reject(Guid.NewGuid(), maxNote, Now);
        Assert.Equal(maxNote, order.DecisionNote);
    }

    [Fact]
    public void Reject_rejects_whitespace_only_note()
    {
        var order = CreatePending();
        Assert.Throws<ArgumentException>(() => order.Reject(Guid.NewGuid(), "   ", Now));
    }

    [Fact]
    public void Confirm_leaves_decision_note_null()
    {
        var order = CreatePending();
        order.Confirm(Guid.NewGuid(), Now);
        Assert.Null(order.DecisionNote);
    }

    [Theory]
    [InlineData(PaymentMethod.BankTransfer)]
    [InlineData(PaymentMethod.SyriatelCash)]
    [InlineData(PaymentMethod.MtnCash)]
    public void Create_accepts_all_defined_methods(PaymentMethod method)
    {
        var order = PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(),
            PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, method, "REF-OK", Now);
        Assert.Equal(method, order.Method);
    }

    [Theory]
    [InlineData(PaymentProduct.FeaturedListing7Days)]
    [InlineData(PaymentProduct.FeaturedListing30Days)]
    public void Create_accepts_all_defined_products(PaymentProduct product)
    {
        var order = PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(),
            product, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, "REF-OK", Now);
        Assert.Equal(product, order.Product);
    }

    [Fact]
    public void Constants_have_expected_values()
    {
        Assert.Equal(3, PaymentOrder.MinimumReferenceLength);
        Assert.Equal(60, PaymentOrder.MaximumReferenceLength);
        Assert.Equal(300, PaymentOrder.MaximumNoteLength);
    }

    [Fact]
    public void PaymentPrice_record_equality()
    {
        var a = new PaymentPrice(100m, "SYP");
        var b = new PaymentPrice(100m, "SYP");
        Assert.Equal(a, b);
    }

    [Fact]
    public void PaymentPrice_record_inequality()
    {
        var a = new PaymentPrice(100m, "SYP");
        var b = new PaymentPrice(200m, "SYP");
        var c = new PaymentPrice(100m, "USD");
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void PaymentErrors_codes_are_distinct()
    {
        var codes = new[]
        {
            PaymentErrors.InvalidRequest.Code,
            PaymentErrors.NotOffered.Code,
            PaymentErrors.ListingNotFound.Code,
            PaymentErrors.ListingNotPublished.Code,
            PaymentErrors.PendingExists.Code,
            PaymentErrors.NotFound.Code,
            PaymentErrors.AlreadyDecided.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void PaymentDecision_enum_values()
    {
        Assert.Equal(1, (int)PaymentDecision.Confirm);
        Assert.Equal(2, (int)PaymentDecision.Reject);
    }

    [Fact]
    public void Create_null_reference_throws()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(),
                PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice,
                PaymentMethod.BankTransfer, null!, Now));
    }

    [Fact]
    public void Reject_null_note_treated_as_empty_and_rejected()
    {
        var order = CreatePending();
        Assert.Throws<ArgumentException>(() => order.Reject(Guid.NewGuid(), null!, Now));
    }
}
