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
    [InlineData(OwnerNoticeKind.PublishingStopped, "أوقفنا النشر من حسابك", "https://diyarak.app/contact")]
    [InlineData(OwnerNoticeKind.PublishingAllowed, "عاد النشر متاحاً لحسابك", "https://diyarak.app/my")]
    [InlineData(OwnerNoticeKind.AgencyApproved, "وافقنا على اسم مكتبك", "https://diyarak.app/my/agency")]
    [InlineData(OwnerNoticeKind.AgencyReviewed, "وصل مكتبك تقييم جديد", "https://diyarak.app/agencies/042ecc0e-8025-4104-948b-3d89c06756ed#reviews")]
    [InlineData(OwnerNoticeKind.ContractorReviewed, "وصل ملفك تقييم جديد", "https://diyarak.app/contractors/042ecc0e-8025-4104-948b-3d89c06756ed#reviews")]
    [InlineData(OwnerNoticeKind.PaymentConfirmed, "أكّدنا دفعتك وميّزنا إعلانك", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    [InlineData(OwnerNoticeKind.PaymentRejected, "لم نؤكد دفعتك", "https://diyarak.app/my/listings/042ecc0e-8025-4104-948b-3d89c06756ed")]
    public void Each_decision_has_its_subject_and_leads_to_the_page_that_shows_it(OwnerNoticeKind kind, string subject, string link)
    {
        EmailMessage message = Valid().Message(kind, [new OwnerNoticeItem(ListingId)]);

        Assert.Equal((subject, link), (message.Subject, message.Link?.AbsoluteUri));
        // The text ends where the link follows.
        Assert.EndsWith(":", message.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "إعلانات تحتاج تأكيدك: 12")]
    [InlineData(OwnerNoticeKind.ListingExpired, "أوقفنا مؤقتاً عرض إعلانات لم تؤكدها، عددها 12")]
    public void A_message_about_several_listings_gives_their_number_and_leads_to_them(OwnerNoticeKind kind, string subject)
    {
        EmailMessage message = Valid().Message(kind, [.. Enumerable.Range(1, 12).Select(number => new OwnerNoticeItem(ListingId, number == 2 ? null : $"شقة {number}"))]);

        Assert.Equal((subject, "https://diyarak.app/my?status=AwaitingConfirmation"), (message.Subject, message.Link?.AbsoluteUri));
        string[] lines = message.Text.Split('\n');
        Assert.Equal(["• شقة 1", "• إعلان بلا عنوان", "• شقة 3"], lines[1..4]);
        Assert.Equal(("• شقة 10", "وغيرها: 2"), (lines[10], lines[11]));
        Assert.Equal(13, lines.Length);
    }

    [Fact]
    public void A_message_names_the_listing_and_says_why()
    {
        EmailMessage message = Valid().Message(OwnerNoticeKind.ListingSuspended, [new OwnerNoticeItem(ListingId, "شقة في حلب", "الصور لعقار آخر.\r\nأضف صور شقتك.")]);

        Assert.Equal("أوقفنا إعلانك — شقة في حلب", message.Subject);
        Assert.Equal(
            ["أوقفت الإدارة إعلانك.", "الإعلان: شقة في حلب", "السبب: الصور لعقار آخر.", "أضف صور شقتك.", "صحّح ما يلزم واطلب مراجعته من صفحته:"],
            message.Text.Split('\n'));
    }

    [Fact]
    public void Only_a_message_about_reviews_can_be_stopped_with_a_link()
    {
        OwnerNoticeItem[] items = [new(ListingId, "ورشة النور")];
        EmailMessage reviewed = Valid().Message(OwnerNoticeKind.ContractorReviewed, items, "token");

        Assert.Equal("https://diyarak.app/alerts/stop/reviews?t=token", reviewed.Stop?.Page.AbsoluteUri);
        Assert.Equal("https://diyarak.app/api/alerts/stop/reviews?t=token", reviewed.Stop?.OneClick.AbsoluteUri);
        Assert.Null(Valid().Message(OwnerNoticeKind.ContractorSuspended, items, "token").Stop);
    }

    [Fact]
    public void A_message_about_reviews_says_how_many_stars_each_has()
    {
        EmailMessage one = Valid().Message(OwnerNoticeKind.ContractorReviewed, [new OwnerNoticeItem(ListingId, "ورشة النور", Rating: 2)]);
        Assert.Contains("الملف: ورشة النور\nالتقييم: 2 من 5 نجوم\n", one.Text, StringComparison.Ordinal);

        EmailMessage two = Valid().Message(OwnerNoticeKind.AgencyReviewed, [new OwnerNoticeItem(ListingId, "مكتب النور", Rating: 1), new OwnerNoticeItem(ListingId, "مكتب النور", Rating: 5)]);
        Assert.Equal("وصلت مكتبك تقييمات جديدة، عددها 2", two.Subject);
        Assert.Equal(["• 1 من 5 نجوم", "• 5 من 5 نجوم"], two.Text.Split('\n')[1..3]);
    }

    [Fact]
    public void A_message_about_a_package_says_when_it_ends_in_damascus()
    {
        var until = new DateTimeOffset(2027, 1, 5, 22, 30, 0, TimeSpan.Zero);
        EmailMessage message = Valid().Message(OwnerNoticeKind.AgencyPackageEnding, [new OwnerNoticeItem(ListingId, "مكتب النور", Until: until)]);

        Assert.Equal("تنتهي باقة مكتبك قريباً", message.Subject);
        Assert.Contains("المكتب: مكتب النور\nتنتهي في 6/1/2027.", message.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("كلمة ", 20, "كلمة كلمة كلمة كلمة كلمة كلمة كلمة كلمة كلمة كلمة…")]
    [InlineData("🏠", 40, "🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠🏠…")]
    [InlineData("a🏠", 40, "a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a🏠a…")]
    public void A_long_name_is_cut_in_the_subject_between_letters_and_whole_in_the_message(string part, int times, string shown)
    {
        string name = string.Concat(Enumerable.Repeat(part, times)).Trim();
        EmailMessage message = Valid().Message(OwnerNoticeKind.ListingApproved, [new OwnerNoticeItem(ListingId, name)]);

        Assert.EndsWith($" — {shown}", message.Subject, StringComparison.Ordinal);
        Assert.Contains(name, message.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_kinds_have_no_message() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid().Message((OwnerNoticeKind)99, [new OwnerNoticeItem(ListingId)]));
}
