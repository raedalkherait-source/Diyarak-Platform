using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_sets_all_fields()
    {
        Guid id = Guid.NewGuid(), listingId = Guid.NewGuid();
        var report = new ListingReport(id, listingId, ListingReportReason.FraudOrScam, "Suspicious", Now);
        Assert.Equal(id, report.Id);
        Assert.Equal(listingId, report.ListingId);
        Assert.Equal(ListingReportReason.FraudOrScam, report.Reason);
        Assert.Equal("Suspicious", report.Comment);
        Assert.Equal(Now, report.CreatedAt);
        Assert.True(report.IsOpen);
        Assert.Null(report.Resolution);
    }

    [Fact]
    public void Constructor_trims_comment()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, "  spaced  ", Now);
        Assert.Equal("spaced", report.Comment);
    }

    [Fact]
    public void Constructor_null_comment_accepted()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Duplicate, null, Now);
        Assert.Null(report.Comment);
    }

    [Fact]
    public void Constructor_whitespace_comment_becomes_null()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Duplicate, "   ", Now);
        Assert.Null(report.Comment);
    }

    [Fact]
    public void Constructor_rejects_empty_id()
    {
        Assert.Throws<ArgumentException>(() =>
            new ListingReport(Guid.Empty, Guid.NewGuid(), ListingReportReason.Other, null, Now));
    }

    [Fact]
    public void Constructor_rejects_empty_listing_id()
    {
        Assert.Throws<ArgumentException>(() =>
            new ListingReport(Guid.NewGuid(), Guid.Empty, ListingReportReason.Other, null, Now));
    }

    [Fact]
    public void Constructor_rejects_undefined_reason()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ListingReport(Guid.NewGuid(), Guid.NewGuid(), (ListingReportReason)999, null, Now));
    }

    [Fact]
    public void Constructor_rejects_too_long_comment()
    {
        string longComment = new('X', ListingReport.MaximumCommentLength + 1);
        Assert.Throws<ArgumentException>(() =>
            new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, longComment, Now));
    }

    [Fact]
    public void Constructor_accepts_boundary_comment()
    {
        string maxComment = new('X', ListingReport.MaximumCommentLength);
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, maxComment, Now);
        Assert.Equal(ListingReport.MaximumCommentLength, report.Comment!.Length);
    }

    [Theory]
    [InlineData(ListingReportReason.FraudOrScam)]
    [InlineData(ListingReportReason.IncorrectInformation)]
    [InlineData(ListingReportReason.AlreadySoldOrRented)]
    [InlineData(ListingReportReason.Duplicate)]
    [InlineData(ListingReportReason.InappropriateContent)]
    [InlineData(ListingReportReason.Other)]
    public void All_reasons_accepted(ListingReportReason reason)
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), reason, null, Now);
        Assert.Equal(reason, report.Reason);
    }

    [Fact]
    public void Resolve_dismissed()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, null, Now);
        Guid moderator = Guid.NewGuid();
        var resolvedAt = Now.AddHours(1);
        report.Resolve(ListingReportResolution.Dismissed, moderator, resolvedAt);

        Assert.False(report.IsOpen);
        Assert.Equal(ListingReportResolution.Dismissed, report.Resolution);
        Assert.Equal(moderator, report.ResolvedByUserId);
        Assert.Equal(resolvedAt, report.ResolvedAt);
    }

    [Fact]
    public void Resolve_listing_suspended()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.FraudOrScam, null, Now);
        report.Resolve(ListingReportResolution.ListingSuspended, Guid.NewGuid(), Now);
        Assert.Equal(ListingReportResolution.ListingSuspended, report.Resolution);
    }

    [Fact]
    public void Resolve_rejects_already_resolved()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, null, Now);
        report.Resolve(ListingReportResolution.Dismissed, Guid.NewGuid(), Now);
        Assert.Throws<InvalidOperationException>(() =>
            report.Resolve(ListingReportResolution.Dismissed, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Resolve_rejects_empty_moderator()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, null, Now);
        Assert.Throws<ArgumentException>(() =>
            report.Resolve(ListingReportResolution.Dismissed, Guid.Empty, Now));
    }

    [Fact]
    public void Resolve_rejects_undefined_resolution()
    {
        var report = new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, null, Now);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            report.Resolve((ListingReportResolution)999, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Restore_roundtrip_resolved()
    {
        Guid id = Guid.NewGuid(), listingId = Guid.NewGuid(), moderator = Guid.NewGuid();
        var resolvedAt = Now.AddDays(1);
        var report = ListingReport.Restore(id, listingId, ListingReportReason.InappropriateContent,
            "Bad content", Now, ListingReportResolution.ListingSuspended, resolvedAt, moderator);

        Assert.Equal(id, report.Id);
        Assert.False(report.IsOpen);
        Assert.Equal(ListingReportResolution.ListingSuspended, report.Resolution);
        Assert.Equal(moderator, report.ResolvedByUserId);
    }

    [Fact]
    public void Restore_open_report()
    {
        var report = ListingReport.Restore(Guid.NewGuid(), Guid.NewGuid(),
            ListingReportReason.Duplicate, null, Now, null, null, null);
        Assert.True(report.IsOpen);
    }

    [Fact]
    public void Restore_rejects_resolved_without_moderator()
    {
        Assert.Throws<ArgumentException>(() =>
            ListingReport.Restore(Guid.NewGuid(), Guid.NewGuid(),
                ListingReportReason.Other, null, Now, ListingReportResolution.Dismissed, Now, null));
    }

    [Fact]
    public void MaximumCommentLength_is_500()
    {
        Assert.Equal(500, ListingReport.MaximumCommentLength);
    }
}

public sealed class ExpandedListingContactOptionsTests
{
    [Fact]
    public void Both_channels_allowed()
    {
        var options = new ListingContactOptions(true, true);
        Assert.True(options.AllowCalls);
        Assert.True(options.AllowWhatsApp);
    }

    [Fact]
    public void Calls_only()
    {
        var options = new ListingContactOptions(true, false);
        Assert.True(options.AllowCalls);
        Assert.False(options.AllowWhatsApp);
    }

    [Fact]
    public void WhatsApp_only()
    {
        var options = new ListingContactOptions(false, true);
        Assert.False(options.AllowCalls);
        Assert.True(options.AllowWhatsApp);
    }

    [Fact]
    public void Rejects_no_channel()
    {
        Assert.Throws<ArgumentException>(() => new ListingContactOptions(false, false));
    }

    [Fact]
    public void Value_object_equality()
    {
        var a = new ListingContactOptions(true, false);
        var b = new ListingContactOptions(true, false);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Value_object_inequality()
    {
        var a = new ListingContactOptions(true, false);
        var b = new ListingContactOptions(false, true);
        Assert.NotEqual(a, b);
    }
}
