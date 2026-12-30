using Diyarak.Api.OwnerNotices;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Messaging.Smtp;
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
    [InlineData(OwnerNoticeKind.ListingSuspended, "أوقفنا إعلانك", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, "راجعنا إعلانك وبقي موقوفاً", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.ListingReinstated, "راجعنا إعلانك وأعدنا نشره", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.ListingApproved, "وافقنا على إعلانك ونشرناه", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.ListingRejected, "لم نوافق على إعلانك", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.ListingExpired, "أوقفنا عرض إعلانك مؤقتاً", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "أما زال إعلانك متاحاً؟", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.AgencyVerified, "وثّقنا مكتبك العقاري", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyRejected, "لم نوثّق مكتبك", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyPackageAssigned, "فعّلنا باقة جديدة لمكتبك", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.AgencyPackageRevoked, "ألغينا باقة لمكتبك", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.AgencyPackageEnding, "تنتهي باقة مكتبك قريباً", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.ProjectSuspended, "أوقفنا أحد مشاريعك", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectKeptSuspended, "راجعنا مشروعك وبقي موقوفاً", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectReinstated, "راجعنا مشروعك وأعدنا نشره", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectApproved, "وافقنا على مشروعك ونشرناه", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectRejected, "لم نوافق على مشروعك", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ContractorSuspended, "أوقفنا ملفك كمقاول", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorKeptSuspended, "راجعنا ملفك وبقي موقوفاً", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorReinstated, "راجعنا ملفك وأعدنا نشره", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorApproved, "وافقنا على ملفك ونشرناه", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorRejected, "لم نوافق على ملفك", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.AgencySuspended, "أوقفنا صفحة مكتبك", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyKeptSuspended, "راجعنا مكتبك وبقي موقوفاً", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyReinstated, "راجعنا مكتبك وأعدنا إظهاره", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyApproved, "وافقنا على اسم مكتبك", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.PaymentConfirmed, "أكّدنا دفعتك وميّزنا إعلانك", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.PaymentRejected, "لم نؤكد دفعتك", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    public void Each_decision_has_its_subject_and_leads_to_the_page_that_shows_it(OwnerNoticeKind kind, string subject, string link)
    {
        EmailMessage message = Valid().Message(kind, ListingId);

        Assert.Equal((subject, link), (message.Subject, message.Link?.AbsoluteUri));
        // The text ends where the link follows.
        Assert.EndsWith(":", message.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "إعلانات تحتاج تأكيدك: 8")]
    [InlineData(OwnerNoticeKind.ListingExpired, "أوقفنا مؤقتاً عرض إعلانات لم تؤكدها، عددها 8")]
    public void A_message_about_several_listings_gives_their_number_and_leads_to_them(OwnerNoticeKind kind, string subject)
    {
        EmailMessage message = Valid().Message(kind, ListingId, 8);

        Assert.Equal((subject, "https://diyarak.app/my?status=AwaitingConfirmation"), (message.Subject, message.Link?.AbsoluteUri));
    }

    [Fact]
    public void Unknown_kinds_have_no_message() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid().Message((OwnerNoticeKind)99, ListingId));
}
