using Diyarak.Market.Application.Payments;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class PaymentOrderTests
{
    private static readonly PaymentPrice SamplePrice = new(50_000m, "SYP");
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static PaymentOrder CreatePending() =>
        PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, "TXN-12345", Now);

    [Fact]
    public void Create_sets_all_fields()
    {
        Guid id = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();

        PaymentOrder order = PaymentOrder.Create(id, userId, PaymentProduct.FeaturedListing30Days, listingId, SamplePrice, PaymentMethod.SyriatelCash, "REF-999", Now);

        Assert.Equal(id, order.Id);
        Assert.Equal(userId, order.UserId);
        Assert.Equal(PaymentProduct.FeaturedListing30Days, order.Product);
        Assert.Equal(listingId, order.ListingId);
        Assert.Equal(SamplePrice, order.Price);
        Assert.Equal(PaymentMethod.SyriatelCash, order.Method);
        Assert.Equal("REF-999", order.PayerReference);
        Assert.Equal(Now, order.CreatedAt);
        Assert.Equal(PaymentOrderStatus.Pending, order.Status);
        Assert.Null(order.DecisionNote);
        Assert.Null(order.DecidedAt);
        Assert.Null(order.DecidedBy);
    }

    [Fact]
    public void Create_trims_reference()
    {
        PaymentOrder order = PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, "  ABC  ", Now);

        Assert.Equal("ABC", order.PayerReference);
    }

    [Theory]
    [InlineData("")]
    [InlineData("AB")]
    [InlineData("  ")]
    public void Create_rejects_short_reference(string reference)
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, reference, Now));
    }

    [Fact]
    public void Create_rejects_reference_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, "REF\t123", Now));
    }

    [Fact]
    public void Create_rejects_too_long_reference()
    {
        string longRef = new('A', PaymentOrder.MaximumReferenceLength + 1);
        Assert.Throws<ArgumentException>(() =>
            PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, longRef, Now));
    }

    [Fact]
    public void Create_accepts_boundary_length_reference()
    {
        string minRef = new('A', PaymentOrder.MinimumReferenceLength);
        string maxRef = new('B', PaymentOrder.MaximumReferenceLength);

        PaymentOrder min = PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, minRef, Now);
        PaymentOrder max = PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, maxRef, Now);

        Assert.Equal(minRef, min.PayerReference);
        Assert.Equal(maxRef, max.PayerReference);
    }

    [Fact]
    public void Create_rejects_undefined_product()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), (PaymentProduct)999, Guid.NewGuid(), SamplePrice, PaymentMethod.BankTransfer, "REF-OK", Now));
    }

    [Fact]
    public void Create_rejects_undefined_method()
    {
        Assert.Throws<ArgumentException>(() =>
            PaymentOrder.Create(Guid.NewGuid(), Guid.NewGuid(), PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), SamplePrice, (PaymentMethod)999, "REF-OK", Now));
    }

    [Fact]
    public void Confirm_sets_paid_status()
    {
        PaymentOrder order = CreatePending();
        Guid moderator = Guid.NewGuid();
        DateTimeOffset decidedAt = Now.AddHours(1);

        order.Confirm(moderator, decidedAt);

        Assert.Equal(PaymentOrderStatus.Paid, order.Status);
        Assert.Equal(moderator, order.DecidedBy);
        Assert.Equal(decidedAt, order.DecidedAt);
    }

    [Fact]
    public void Reject_sets_rejected_status_and_note()
    {
        PaymentOrder order = CreatePending();
        Guid moderator = Guid.NewGuid();

        order.Reject(moderator, "Invalid transfer", Now.AddHours(1));

        Assert.Equal(PaymentOrderStatus.Rejected, order.Status);
        Assert.Equal("Invalid transfer", order.DecisionNote);
    }

    [Fact]
    public void Reject_requires_non_empty_note()
    {
        PaymentOrder order = CreatePending();

        Assert.Throws<ArgumentException>(() => order.Reject(Guid.NewGuid(), "", Now));
    }

    [Fact]
    public void Reject_rejects_too_long_note()
    {
        PaymentOrder order = CreatePending();
        string longNote = new('X', PaymentOrder.MaximumNoteLength + 1);

        Assert.Throws<ArgumentException>(() => order.Reject(Guid.NewGuid(), longNote, Now));
    }

    [Fact]
    public void Cannot_confirm_already_confirmed()
    {
        PaymentOrder order = CreatePending();
        order.Confirm(Guid.NewGuid(), Now);

        Assert.Throws<InvalidOperationException>(() => order.Confirm(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Cannot_reject_already_rejected()
    {
        PaymentOrder order = CreatePending();
        order.Reject(Guid.NewGuid(), "Bad ref", Now);

        Assert.Throws<InvalidOperationException>(() => order.Reject(Guid.NewGuid(), "Again", Now));
    }

    [Fact]
    public void Cannot_confirm_after_rejection()
    {
        PaymentOrder order = CreatePending();
        order.Reject(Guid.NewGuid(), "Wrong", Now);

        Assert.Throws<InvalidOperationException>(() => order.Confirm(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Cannot_reject_after_confirmation()
    {
        PaymentOrder order = CreatePending();
        order.Confirm(Guid.NewGuid(), Now);

        Assert.Throws<InvalidOperationException>(() => order.Reject(Guid.NewGuid(), "Too late", Now));
    }

    [Theory]
    [InlineData(PaymentProduct.FeaturedListing7Days, 7)]
    [InlineData(PaymentProduct.FeaturedListing30Days, 30)]
    public void FeaturedDays_returns_correct_duration(PaymentProduct product, int expected)
    {
        Assert.Equal(expected, PaymentProducts.FeaturedDays(product));
    }

    [Fact]
    public void FeaturedDays_throws_for_undefined_product()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaymentProducts.FeaturedDays((PaymentProduct)999));
    }
}
