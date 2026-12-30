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
    [InlineData(OwnerNoticeKind.ListingSuspended, "ديارك: أوقفت الإدارة إعلانك. السبب وطلب المراجعة في صفحته:")]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, "ديارك: راجعت الإدارة إعلانك وأبقته موقوفاً. السبب الجديد:")]
    [InlineData(OwnerNoticeKind.ListingReinstated, "ديارك: راجعت الإدارة إعلانك وأعادت نشره.")]
    [InlineData(OwnerNoticeKind.ListingApproved, "ديارك: وافقت الإدارة على إعلانك ونشرته، ويظهر الآن للزوار.")]
    [InlineData(OwnerNoticeKind.ListingRejected, "ديارك: لم توافق الإدارة على إعلانك. صحّحه وأرسله مجدداً. السبب:")]
    [InlineData(OwnerNoticeKind.ListingExpired, "ديارك: أوقفنا عرض إعلانك مؤقتاً. إن كان متاحاً فأعد تفعيله:")]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "ديارك: أما زال إعلانك متاحاً؟ أكّد خلال أسبوع وإلا أوقفنا عرضه:")]
    [InlineData(OwnerNoticeKind.PaymentConfirmed, "ديارك: أكّدت الإدارة دفعتك وميّزت إعلانك. تاريخ الانتهاء:")]
    [InlineData(OwnerNoticeKind.PaymentRejected, "ديارك: لم تؤكد الإدارة دفعتك لتمييز إعلانك. السبب:")]
    public void Each_decision_has_its_message_and_a_link_to_the_owners_listing_page(OwnerNoticeKind kind, string firstLine)
    {
        string[] lines = Valid().Message(kind, ListingId).Split('\n');

        Assert.Equal([firstLine, "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed"], lines);
    }

    [Theory]
    [InlineData(OwnerNoticeKind.AgencyVerified, "ديارك: وثّقت الإدارة مكتبك العقاري.", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyRejected, "ديارك: لم يُوثّق مكتبك. السبب في صفحته:", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyPackageAssigned, "ديارك: فعّلت الإدارة باقة جديدة لمكتبك:", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.AgencyPackageEnding, "ديارك: تنتهي باقة مكتبك قريباً. التفاصيل:", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.ProjectSuspended, "ديارك: أوقفنا أحد مشاريعك. السبب:", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectKeptSuspended, "ديارك: راجعنا مشروعك وبقي موقوفاً:", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectReinstated, "ديارك: راجعنا مشروعك وأعدنا نشره.", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectApproved, "ديارك: وافقنا على مشروعك ونشرناه.", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectRejected, "ديارك: لم نوافق على مشروعك. السبب:", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ContractorSuspended, "ديارك: أوقفنا ملفك كمقاول. السبب:", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorKeptSuspended, "ديارك: راجعنا ملفك وبقي موقوفاً:", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorReinstated, "ديارك: راجعنا ملفك وأعدنا نشره.", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorApproved, "ديارك: وافقنا على ملفك ونشرناه.", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorRejected, "ديارك: لم نوافق على ملفك. السبب:", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.AgencySuspended, "ديارك: أوقفنا صفحة مكتبك. السبب:", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyKeptSuspended, "ديارك: راجعنا مكتبك وبقي موقوفاً:", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyReinstated, "ديارك: راجعنا مكتبك وأعدنا إظهاره.", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyApproved, "ديارك: وافقنا على اسم مكتبك.", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyPackageRevoked, "ديارك: ألغت الإدارة باقة لمكتبك. حصتك الآن:", "https://diyarak.app/my")]
    public void Agency_decisions_link_to_the_page_that_shows_them(OwnerNoticeKind kind, string firstLine, string link)
    {
        // The id is the agency's or the package's; neither page needs it, as each shows the owner's own agency.
        string[] lines = Valid().Message(kind, ListingId).Split('\n');

        Assert.Equal([firstLine, link], lines);
    }

    [Theory]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "ديارك: إعلانات تحتاج تأكيدك: 8. أكّد المتاح خلال أسبوع وإلا أوقفنا عرضها:")]
    [InlineData(OwnerNoticeKind.ListingExpired, "ديارك: أوقفنا مؤقتاً عرض إعلانات لم تؤكدها، عددها 8. أعد تفعيل المتاح:")]
    public void A_message_about_several_listings_gives_their_number_and_leads_to_them(OwnerNoticeKind kind, string firstLine) =>
        Assert.Equal([firstLine, "https://diyarak.app/my?status=AwaitingConfirmation"], Valid().Message(kind, ListingId, 8).Split('\n'));

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void No_message_costs_more_parts_than_its_link_makes_necessary(int count)
    {
        foreach (OwnerNoticeKind kind in Enum.GetValues<OwnerNoticeKind>())
        {
            string message = Valid().Message(kind, ListingId, count);

            // One Arabic part holds 70 letters, two hold 67 each.
            bool longLink = message.Contains("/my/listings/", StringComparison.Ordinal) || message.Contains('?', StringComparison.Ordinal);
            int limit = longLink ? 134 : 70;
            Assert.True(message.Length <= limit, $"{kind}: {message.Length} letters, {limit} allowed");
        }
    }

    [Fact]
    public void Unknown_kinds_have_no_message() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid().Message((OwnerNoticeKind)99, ListingId));
}
