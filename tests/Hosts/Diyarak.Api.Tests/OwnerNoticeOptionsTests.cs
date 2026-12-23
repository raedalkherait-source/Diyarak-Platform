using Diyarak.Api.OwnerNotices;
using Diyarak.Market.Application.Moderation;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OwnerNoticeOptionsTests
{
    private static readonly Guid ListingId = Guid.Parse("042ecc0e-8025-4104-948b-3d89c06756ed");

    private static OwnerNoticeOptions Valid(
        int windowStart = 9,
        int windowEnd = 21,
        int interval = 15,
        int maxNotices = 200,
        int maxAgeHours = 72,
        Uri? portalUrl = null) => new()
        {
            Enabled = true,
            WindowStartHour = windowStart,
            WindowEndHour = windowEnd,
            IntervalMinutes = interval,
            MaximumNoticesPerRun = maxNotices,
            MaximumAgeHours = maxAgeHours,
            PortalUrl = portalUrl ?? new Uri("https://diyarak.app"),
        };

    [Fact]
    public void Defaults_are_valid_once_enabled_with_a_portal_url()
    {
        var options = new OwnerNoticeOptions { Enabled = true, PortalUrl = new Uri("https://diyarak.app") };
        options.Validate();
        Assert.Equal((9, 21, 15, 200, 72), (options.WindowStartHour, options.WindowEndHour, options.IntervalMinutes, options.MaximumNoticesPerRun, options.MaximumAgeHours));
    }

    [Fact]
    public void Disabled_options_are_not_validated() => new OwnerNoticeOptions { Enabled = false, WindowStartHour = 30 }.Validate();

    [Theory]
    [InlineData(-1, 21)]
    [InlineData(21, 9)]
    [InlineData(9, 9)]
    [InlineData(9, 25)]
    public void Invalid_windows_are_rejected(int start, int end) =>
        Assert.Throws<InvalidOperationException>(() => Valid(windowStart: start, windowEnd: end).Validate());

    [Theory]
    [InlineData(4, 200, 72)]
    [InlineData(1441, 200, 72)]
    [InlineData(15, 0, 72)]
    [InlineData(15, 10_001, 72)]
    [InlineData(15, 200, 0)]
    [InlineData(15, 200, 721)]
    public void Invalid_limits_are_rejected(int interval, int maxNotices, int maxAgeHours) =>
        Assert.Throws<InvalidOperationException>(() => Valid(interval: interval, maxNotices: maxNotices, maxAgeHours: maxAgeHours).Validate());

    [Fact]
    public void A_relative_or_missing_portal_url_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => Valid(portalUrl: new Uri("/my", UriKind.Relative)).Validate());
        Assert.Throws<InvalidOperationException>(() => new OwnerNoticeOptions { Enabled = true }.Validate());
    }

    [Theory]
    [InlineData(OwnerNoticeKind.ListingSuspended, "ديارك: أوقفت الإدارة أحد إعلاناتك. السبب وطلب المراجعة في صفحة الإعلان:")]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, "ديارك: راجعت الإدارة إعلانك وأبقته موقوفاً. الملاحظة الجديدة في صفحة الإعلان:")]
    [InlineData(OwnerNoticeKind.ListingReinstated, "ديارك: راجعت الإدارة إعلانك وأعادت نشره.")]
    public void Each_decision_has_its_message_and_a_link_to_the_owners_listing_page(OwnerNoticeKind kind, string firstLine)
    {
        string[] lines = Valid().Message(kind, ListingId).Split('\n');

        Assert.Equal([firstLine, "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed"], lines);
    }

    [Fact]
    public void Unknown_kinds_have_no_message() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid().Message((OwnerNoticeKind)9, ListingId));
}
