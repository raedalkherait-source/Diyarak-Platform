using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ListingReportTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static ListingReport CreateReport(
        ListingReportReason reason = ListingReportReason.FraudOrScam,
        string? comment = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), reason, comment, Now);

    [Fact]
    public void Constructor_sets_all_fields()
    {
        Guid id = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();
        var report = new ListingReport(id, listingId, ListingReportReason.Duplicate, "test", Now);

        Assert.Equal(id, report.Id);
        Assert.Equal(listingId, report.ListingId);
        Assert.Equal(ListingReportReason.Duplicate, report.Reason);
        Assert.Equal("test", report.Comment);
        Assert.Equal(Now, report.CreatedAt);
        Assert.True(report.IsOpen);
        Assert.Null(report.Resolution);
    }

    [Fact]
    public void Constructor_trims_comment()
    {
        var report = CreateReport(comment: "  trimmed  ");
        Assert.Equal("trimmed", report.Comment);
    }

    [Fact]
    public void Constructor_treats_whitespace_comment_as_null()
    {
        var report = CreateReport(comment: "   ");
        Assert.Null(report.Comment);
    }

    [Fact]
    public void Constructor_rejects_empty_report_id()
    {
        Assert.Throws<ArgumentException>(() =>
            new ListingReport(Guid.Empty, Guid.NewGuid(), ListingReportReason.FraudOrScam, null, Now));
    }

    [Fact]
    public void Constructor_rejects_empty_listing_id()
    {
        Assert.Throws<ArgumentException>(() =>
            new ListingReport(Guid.NewGuid(), Guid.Empty, ListingReportReason.FraudOrScam, null, Now));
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
        string longComment = new('x', ListingReport.MaximumCommentLength + 1);
        Assert.Throws<ArgumentException>(() => CreateReport(comment: longComment));
    }

    [Fact]
    public void Constructor_accepts_boundary_length_comment()
    {
        string maxComment = new('x', ListingReport.MaximumCommentLength);
        var report = CreateReport(comment: maxComment);
        Assert.Equal(ListingReport.MaximumCommentLength, report.Comment!.Length);
    }

    [Theory]
    [InlineData(ListingReportReason.FraudOrScam)]
    [InlineData(ListingReportReason.IncorrectInformation)]
    [InlineData(ListingReportReason.AlreadySoldOrRented)]
    [InlineData(ListingReportReason.Duplicate)]
    [InlineData(ListingReportReason.InappropriateContent)]
    [InlineData(ListingReportReason.Other)]
    public void Constructor_accepts_all_defined_reasons(ListingReportReason reason)
    {
        var report = CreateReport(reason: reason);
        Assert.Equal(reason, report.Reason);
    }

    [Fact]
    public void Resolve_sets_resolution_fields()
    {
        var report = CreateReport();
        Guid moderator = Guid.NewGuid();
        DateTimeOffset resolvedAt = Now.AddHours(1);

        report.Resolve(ListingReportResolution.Dismissed, moderator, resolvedAt);

        Assert.False(report.IsOpen);
        Assert.Equal(ListingReportResolution.Dismissed, report.Resolution);
        Assert.Equal(moderator, report.ResolvedByUserId);
        Assert.Equal(resolvedAt, report.ResolvedAt);
    }

    [Fact]
    public void Resolve_rejects_undefined_resolution()
    {
        var report = CreateReport();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            report.Resolve((ListingReportResolution)999, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Resolve_rejects_empty_moderator_id()
    {
        var report = CreateReport();
        Assert.Throws<ArgumentException>(() =>
            report.Resolve(ListingReportResolution.Dismissed, Guid.Empty, Now));
    }

    [Fact]
    public void Resolve_twice_throws()
    {
        var report = CreateReport();
        report.Resolve(ListingReportResolution.Dismissed, Guid.NewGuid(), Now);

        Assert.Throws<InvalidOperationException>(() =>
            report.Resolve(ListingReportResolution.ListingSuspended, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Restore_roundtrip_resolved_report()
    {
        Guid id = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();
        Guid moderator = Guid.NewGuid();
        DateTimeOffset resolvedAt = Now.AddHours(2);

        ListingReport restored = ListingReport.Restore(
            id, listingId, ListingReportReason.Other, "note", Now,
            ListingReportResolution.ListingSuspended, resolvedAt, moderator);

        Assert.False(restored.IsOpen);
        Assert.Equal(ListingReportResolution.ListingSuspended, restored.Resolution);
        Assert.Equal(moderator, restored.ResolvedByUserId);
    }

    [Fact]
    public void Restore_unresolved_report()
    {
        ListingReport restored = ListingReport.Restore(
            Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.FraudOrScam,
            null, Now, null, null, null);

        Assert.True(restored.IsOpen);
    }

    [Fact]
    public void Restore_rejects_resolved_without_moderator()
    {
        Assert.Throws<ArgumentException>(() =>
            ListingReport.Restore(
                Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.FraudOrScam,
                null, Now, ListingReportResolution.Dismissed, null, null));
    }

    [Fact]
    public void MaximumCommentLength_is_500()
    {
        Assert.Equal(500, ListingReport.MaximumCommentLength);
    }
}
