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
    [InlineData(OwnerNoticeKind.ListingApproved, "ديارك: وافقت الإدارة على إعلانك ونشرته، ويظهر الآن للزوار.")]
    [InlineData(OwnerNoticeKind.ListingRejected, "ديارك: لم توافق الإدارة على نشر إعلانك. السبب في صفحة الإعلان، وبعد التصحيح أرسله مجدداً:")]
    [InlineData(OwnerNoticeKind.ListingExpired, "ديارك: أوقفنا عرض إعلانك مؤقتاً لأنك لم تؤكد منذ مدة أنه ما زال متاحاً. إن كان متاحاً فأعد تفعيله من صفحة الإعلان:")]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "ديارك: هل ما زال إعلانك متاحاً؟ أكّد ذلك من صفحة الإعلان خلال أسبوع، وإلا أوقفنا عرضه مؤقتاً:")]
    [InlineData(OwnerNoticeKind.PaymentConfirmed, "ديارك: أكّدت الإدارة دفعتك وفعّلت تمييز إعلانك. تاريخ الانتهاء في صفحة الإعلان:")]
    [InlineData(OwnerNoticeKind.PaymentRejected, "ديارك: لم تؤكد الإدارة دفعتك لتمييز إعلانك. السبب في صفحة الإعلان:")]
    public void Each_decision_has_its_message_and_a_link_to_the_owners_listing_page(OwnerNoticeKind kind, string firstLine)
    {
        string[] lines = Valid().Message(kind, ListingId).Split('\n');

        Assert.Equal([firstLine, "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed"], lines);
    }

    [Theory]
    [InlineData(OwnerNoticeKind.AgencyVerified, "ديارك: وثّقت الإدارة مكتبك العقاري، وتظهر علامة التوثيق الآن على صفحته وإعلاناته.", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyRejected, "ديارك: لم توافق الإدارة على توثيق مكتبك. السبب وإعادة الطلب في صفحة المكتب:", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyPackageAssigned, "ديارك: فعّلت الإدارة باقة جديدة لمكتبك. عدد الإعلانات وتاريخ الانتهاء في صفحة إعلاناتك:", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.AgencyPackageEnding, "ديارك: تنتهي باقة مكتبك قريباً. التاريخ في صفحة إعلاناتك. لتجديدها تواصل معنا قبل انتهائها:", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.ProjectSuspended, "ديارك: أوقفت الإدارة أحد مشاريعك. السبب وطلب المراجعة في صفحة مشاريعك:", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectKeptSuspended, "ديارك: راجعت الإدارة مشروعك وأبقته موقوفاً. السبب الجديد في صفحة مشاريعك:", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectReinstated, "ديارك: راجعت الإدارة مشروعك وأعادت نشره.", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectApproved, "ديارك: وافقت الإدارة على مشروعك ونشرته، ويظهر الآن للزوار.", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ProjectRejected, "ديارك: لم توافق الإدارة على نشر مشروعك. السبب في صفحة مشاريعك، وبعد التصحيح أرسله مجدداً:", "https://diyarak.app/my/projects")]
    [InlineData(OwnerNoticeKind.ContractorSuspended, "ديارك: أوقفت الإدارة ملفك في دليل المقاولين. السبب وطلب المراجعة في صفحة ملفك:", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorKeptSuspended, "ديارك: راجعت الإدارة ملفك في دليل المقاولين وأبقته موقوفاً. السبب الجديد في صفحة ملفك:", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorReinstated, "ديارك: راجعت الإدارة ملفك وأعادت نشره في دليل المقاولين.", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorApproved, "ديارك: وافقت الإدارة على ملفك ونشرته في دليل المقاولين.", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.ContractorRejected, "ديارك: لم توافق الإدارة على نشر ملفك في دليل المقاولين. السبب في صفحة ملفك، وبعد التصحيح أرسله مجدداً:", "https://diyarak.app/my/contractor")]
    [InlineData(OwnerNoticeKind.AgencySuspended, "ديارك: أوقفت الإدارة صفحة مكتبك. السبب وطلب المراجعة في صفحة مكتبك:", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyKeptSuspended, "ديارك: راجعت الإدارة مكتبك وأبقته موقوفاً. السبب الجديد في صفحة مكتبك:", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyReinstated, "ديارك: راجعت الإدارة مكتبك وأعادت إظهاره في الموقع.", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyApproved, "ديارك: وافقت الإدارة على اسم مكتبك، ويظهر الآن للزوار.", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyPackageRevoked, "ديارك: ألغت الإدارة إحدى باقات مكتبك. حصتك الحالية في صفحة إعلاناتك:", "https://diyarak.app/my")]
    public void Agency_decisions_link_to_the_page_that_shows_them(OwnerNoticeKind kind, string firstLine, string link)
    {
        // The id is the agency's or the package's; neither page needs it, as each shows the owner's own agency.
        string[] lines = Valid().Message(kind, ListingId).Split('\n');

        Assert.Equal([firstLine, link], lines);
    }

    [Theory]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "ديارك: إعلانات تحتاج تأكيدك: 8. أكّد خلال أسبوع أنها ما زالت متاحة، وإلا أوقفنا عرضها مؤقتاً:")]
    [InlineData(OwnerNoticeKind.ListingExpired, "ديارك: أوقفنا عرض إعلانات لك مؤقتاً لأنك لم تؤكد منذ مدة أنها ما زالت متاحة. عددها: 8. أعد تفعيل المتاح منها:")]
    public void A_message_about_several_listings_gives_their_number_and_leads_to_them(OwnerNoticeKind kind, string firstLine) =>
        Assert.Equal([firstLine, "https://diyarak.app/my?status=AwaitingConfirmation"], Valid().Message(kind, ListingId, 8).Split('\n'));

    [Fact]
    public void Unknown_kinds_have_no_message() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid().Message((OwnerNoticeKind)99, ListingId));
}
