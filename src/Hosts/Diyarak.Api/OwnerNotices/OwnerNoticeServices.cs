using System.Globalization;
using Diyarak.Api.Messaging;
using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Statistics;
using Diyarak.Platform.Messaging.Smtp;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.OwnerNotices;

/// <summary>Configuration section <c>OwnerNotices</c> (ADR-0094, ADR-0096).</summary>
internal sealed class OwnerNoticeOptions
{
    public const string SectionName = "OwnerNotices";

    /// <summary>Off by default, because it needs a mail server.</summary>
    public bool Enabled { get; init; }

    /// <summary>Local (Damascus) hours in which notices may be sent, [start, end).</summary>
    public int WindowStartHour { get; init; } = 9;

    public int WindowEndHour { get; init; } = 21;

    public int IntervalMinutes { get; init; } = 15;

    /// <summary>Upper bound of messages per run, so a fault does not empty the mailbox's allowance.</summary>
    public int MaximumNoticesPerRun { get; init; } = 200;

    /// <summary>Older notices expire unsent, e.g. after notices were turned off for a while.</summary>
    public int MaximumAgeHours { get; init; } = 72;

    /// <summary>Public portal URL used in the message, e.g. https://diyarak.app.</summary>
    public Uri? PortalUrl { get; init; }

    public void Validate()
    {
        if (!Enabled)
            return;

        if (WindowStartHour is < 0 or > 23 || WindowEndHour is < 1 or > 24 || WindowStartHour >= WindowEndHour)
            throw new InvalidOperationException($"{SectionName}: the sending window must satisfy 0 <= start < end <= 24.");

        if (IntervalMinutes is < 5 or > 1440 || MaximumNoticesPerRun is < 1 or > 10_000 || MaximumAgeHours is < 1 or > 720)
            throw new InvalidOperationException($"{SectionName}: IntervalMinutes must be 5-1440, MaximumNoticesPerRun 1-10000 and MaximumAgeHours 1-720.");

        if (PortalUrl is not { IsAbsoluteUri: true })
            throw new InvalidOperationException($"{SectionName}:PortalUrl must be an absolute URL.");
    }

    /// <summary>
    /// The message for a decision: what happened, to what, why, and what to do next on the page behind the link, which is the
    /// owner's page of the listing, or of the agency, the projects, the profile or the packages. A payment is shown on the page of
    /// the listing it was for (ADR-0115). A message about several listings leads to the list of those that wait for the owner
    /// (ADR-0163).
    /// </summary>
    internal EmailMessage Message(OwnerNoticeKind kind, IReadOnlyList<OwnerNoticeItem> items, string? stopToken = null)
    {
        int count = items.Count;
        (string subject, string happened, string next, string path) = kind switch
        {
            OwnerNoticeKind.ListingSuspended => ("أوقفنا إعلانك", "أوقفت الإدارة إعلانك.", "صحّح ما يلزم واطلب مراجعته من صفحته:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.ListingKeptSuspended => ("راجعنا إعلانك وبقي موقوفاً", "راجعت الإدارة إعلانك وأبقته موقوفاً.", "تجد إعلانك هنا:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.ListingReinstated => ("راجعنا إعلانك وأعدنا نشره", "راجعت الإدارة إعلانك وأعادت نشره.", "تجد إعلانك هنا:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.ListingApproved => ("وافقنا على إعلانك ونشرناه", "وافقت الإدارة على إعلانك ونشرته، ويظهر الآن للزوار.", "تجد إعلانك هنا:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.ListingRejected => ("لم نوافق على إعلانك", "لم توافق الإدارة على إعلانك.", "صحّحه وأرسله مجدداً من صفحته:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.ListingExpired when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"أوقفنا مؤقتاً عرض إعلانات لم تؤكدها، عددها {count}"), "لم تؤكد أن هذه الإعلانات ما زالت متاحة، فأوقفنا عرضها مؤقتاً.", "إن كان بعضها متاحاً فأعد تفعيله:", WaitingListingsPath),
            OwnerNoticeKind.ListingConfirmationRequested when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"إعلانات تحتاج تأكيدك: {count}"), "أما زالت هذه الإعلانات متاحة؟", "أكّد المتاح منها خلال أسبوع، وإلا أوقفنا عرضه مؤقتاً:", WaitingListingsPath),
            OwnerNoticeKind.ListingExpired => ("أوقفنا عرض إعلانك مؤقتاً", "لم تؤكد أن إعلانك ما زال متاحاً، فأوقفنا عرضه مؤقتاً.", "إن كان متاحاً فأعد تفعيله:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.ListingConfirmationRequested => ("أما زال إعلانك متاحاً؟", "أما زال إعلانك متاحاً؟", "أكّد أنه متاح خلال أسبوع، وإلا أوقفنا عرضه مؤقتاً:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.AgencyVerified => ("وثّقنا مكتبك العقاري", "وثّقت الإدارة مكتبك العقاري.", "تجد مكتبك هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyRejected => ("لم نوثّق مكتبك", "لم توثّق الإدارة مكتبك.", "تجد مكتبك هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyPackageAssigned => ("فعّلنا باقة جديدة لمكتبك", "فعّلت الإدارة باقة جديدة لمكتبك.", "تجد حصتك هنا:", "/my"),
            OwnerNoticeKind.AgencyPackageRevoked => ("ألغينا باقة لمكتبك", "ألغت الإدارة باقة لمكتبك.", "تجد حصتك الآن هنا:", "/my"),
            OwnerNoticeKind.AgencyPackageEnding => ("تنتهي باقة مكتبك قريباً", "تنتهي باقة مكتبك قريباً.", "تجد التفاصيل هنا:", "/my"),
            OwnerNoticeKind.ProjectSuspended => ("أوقفنا أحد مشاريعك", "أوقفت الإدارة أحد مشاريعك.", "تجد مشاريعك هنا:", "/my/projects"),
            OwnerNoticeKind.ProjectKeptSuspended => ("راجعنا مشروعك وبقي موقوفاً", "راجعت الإدارة مشروعك وأبقته موقوفاً.", "تجد مشاريعك هنا:", "/my/projects"),
            OwnerNoticeKind.ProjectReinstated => ("راجعنا مشروعك وأعدنا نشره", "راجعت الإدارة مشروعك وأعادت نشره.", "تجد مشاريعك هنا:", "/my/projects"),
            OwnerNoticeKind.ProjectApproved => ("وافقنا على مشروعك ونشرناه", "وافقت الإدارة على مشروعك ونشرته، ويظهر الآن للزوار.", "تجد مشاريعك هنا:", "/my/projects"),
            OwnerNoticeKind.ProjectRejected => ("لم نوافق على مشروعك", "لم توافق الإدارة على مشروعك.", "صحّحه وأرسله مجدداً من هنا:", "/my/projects"),
            OwnerNoticeKind.ContractorSuspended => ("أوقفنا ملفك كمقاول", "أوقفت الإدارة ملفك كمقاول.", "تجد ملفك هنا:", "/my/contractor"),
            OwnerNoticeKind.ContractorKeptSuspended => ("راجعنا ملفك وبقي موقوفاً", "راجعت الإدارة ملفك كمقاول وأبقته موقوفاً.", "تجد ملفك هنا:", "/my/contractor"),
            OwnerNoticeKind.ContractorReinstated => ("راجعنا ملفك وأعدنا نشره", "راجعت الإدارة ملفك كمقاول وأعادت نشره.", "تجد ملفك هنا:", "/my/contractor"),
            OwnerNoticeKind.ContractorApproved => ("وافقنا على ملفك ونشرناه", "وافقت الإدارة على ملفك كمقاول ونشرته، ويظهر الآن للزوار.", "تجد ملفك هنا:", "/my/contractor"),
            OwnerNoticeKind.ContractorRejected => ("لم نوافق على ملفك", "لم توافق الإدارة على ملفك كمقاول.", "صحّحه وأرسله مجدداً من هنا:", "/my/contractor"),
            OwnerNoticeKind.AgencySuspended => ("أوقفنا صفحة مكتبك", "أوقفت الإدارة صفحة مكتبك.", "تجد مكتبك هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyKeptSuspended => ("راجعنا مكتبك وبقي موقوفاً", "راجعت الإدارة مكتبك وأبقته موقوفاً.", "تجد مكتبك هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyReinstated => ("راجعنا مكتبك وأعدنا إظهاره", "راجعت الإدارة مكتبك وأعادت إظهار صفحته.", "تجد مكتبك هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyApproved => ("وافقنا على اسم مكتبك", "وافقت الإدارة على اسم مكتبك، وتظهر صفحته الآن للزوار.", "تجد مكتبك هنا:", "/my/agency"),
            OwnerNoticeKind.PublishingStopped => ("أوقفنا النشر من حسابك", "أوقفت الإدارة النشر من حسابك وأخفت ما نشرته. تبقى بياناتك محفوظة، ويمكنك الدخول إلى حسابك.", "إن كان في الأمر خطأ فراسلنا من صفحة التواصل:", "/contact"),
            OwnerNoticeKind.PublishingAllowed => ("عاد النشر متاحاً لحسابك", "سمحت الإدارة لحسابك بالنشر من جديد. ما أُوقف من إعلاناتك يبقى موقوفاً حتى تراجعه الإدارة.", "اطلب مراجعته من صفحته:", "/my"),
            OwnerNoticeKind.AgencyReviewed when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"وصلت مكتبك تقييمات جديدة، عددها {count}"), "وصلت مكتبك تقييمات جديدة:", ReadReviews, $"/agencies/{items[0].PageId:D}#reviews"),
            OwnerNoticeKind.ContractorReviewed when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"وصلت ملفك تقييمات جديدة، عددها {count}"), "وصلت ملفك كمقاول تقييمات جديدة:", ReadReviews, $"/contractors/{items[0].PageId:D}#reviews"),
            OwnerNoticeKind.AgencyReviewed => ("وصل مكتبك تقييم جديد", "قيّم أحد الزوار مكتبك.", ReadReview, $"/agencies/{items[0].PageId:D}#reviews"),
            OwnerNoticeKind.ContractorReviewed => ("وصل ملفك تقييم جديد", "قيّم أحد الزوار ملفك كمقاول.", ReadReview, $"/contractors/{items[0].PageId:D}#reviews"),
            OwnerNoticeKind.PaymentConfirmed => ("أكّدنا دفعتك وميّزنا إعلانك", "أكّدت الإدارة دفعتك وميّزت إعلانك.", "تجد تاريخ انتهاء التمييز في صفحته:", ListingPath(items[0].PageId)),
            OwnerNoticeKind.PaymentRejected => ("لم نؤكد دفعتك", "لم تؤكد الإدارة دفعتك لتمييز إعلانك.", "تجد إعلانك هنا:", ListingPath(items[0].PageId)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        var lines = new List<string> { happened };
        if (count > 1)
        {
            lines.AddRange(items.Take(MaximumNames).Select(item => $"• {(item.Rating is { } stars ? Stars(stars) : item.Name ?? "إعلان بلا عنوان")}"));
            if (count > MaximumNames)
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"وغيرها: {count - MaximumNames}"));
        }
        else
        {
            OwnerNoticeItem item = items[0];
            if (item.Name is { } name)
            {
                lines.Add($"{Label(kind)}: {name}");
                // Several decisions on one day would otherwise look the same in the list of a mailbox.
                if (OwnerNoticeRules.SubjectOf(kind) is OwnerNoticeSubject.Listing or OwnerNoticeSubject.Project or OwnerNoticeSubject.PaymentOrder)
                    subject = $"{subject} — {Shorten(name)}";
            }

            if (item.Rating is { } rating)
                lines.Add($"التقييم: {Stars(rating)}");

            if (item.Reason is { } reason)
                lines.Add($"السبب: {reason.ReplaceLineEndings("\n")}");

            if (item.Until is { } until)
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"تنتهي في {StatisticsCalendar.Today(until):d/M/yyyy}."));
        }

        lines.Add(next);
        // Only reviews: the rest says what owners need to know about what is theirs (ADR-0291, ADR-0326).
        EmailStop? stop = stopToken is not null && OwnerNoticeRules.SubjectOf(kind) == OwnerNoticeSubject.Review
            ? new EmailStop(new Uri(PortalUrl!, $"/alerts/stop/reviews?t={stopToken}"), new Uri(PortalUrl!, $"/api/alerts/stop/reviews?t={stopToken}"))
            : null;
        return new EmailMessage(subject, string.Join('\n', lines), new Uri(PortalUrl!, path), Stop: stop);
    }

    private const string ReadReview = "اقرأه وردّ عليه في صفحتك، أو أبلغ عنه إن خالف القواعد:";

    private const string ReadReviews = "اقرأها وردّ عليها في صفحتك، أو أبلغ عمّا يخالف القواعد منها:";

    private static string Stars(int rating) => string.Create(CultureInfo.InvariantCulture, $"{rating} من 5 نجوم");

    /// <summary>So many listings or reviews are named in one message.</summary>
    private const int MaximumNames = 10;

    private static string Label(OwnerNoticeKind kind) => OwnerNoticeRules.SubjectOf(kind) switch
    {
        OwnerNoticeSubject.Listing or OwnerNoticeSubject.PaymentOrder => "الإعلان",
        OwnerNoticeSubject.Project => "المشروع",
        OwnerNoticeSubject.Contractor => "الملف",
        OwnerNoticeSubject.Review when kind == OwnerNoticeKind.ContractorReviewed => "الملف",
        _ => "المكتب",
    };

    /// <summary>Mailboxes show about this much of a subject. The message has the whole name.</summary>
    private static string Shorten(string name)
    {
        const int length = 50;
        if (name.Length <= length)
            return name;

        int space = name.LastIndexOf(' ', length);
        int end = space > 0 ? space : length;
        return $"{name[..(char.IsLowSurrogate(name[end]) ? end - 1 : end)]}…";
    }

    private const string WaitingListingsPath = "/my?status=AwaitingConfirmation";

    private static string ListingPath(Guid listingId) =>
        string.Create(CultureInfo.InvariantCulture, $"/my/listings/{listingId:D}");
}

/// <summary>Sends notices as email to the owner's address.</summary>
internal sealed partial class EmailOwnerNoticeNotifier(
    IAccountEmailLookup emails,
    SmtpEmailSender sender,
    OwnerNoticeOptions options,
    AlertStopTokens stopTokens,
    ILogger<EmailOwnerNoticeNotifier> logger) : IOwnerNoticeNotifier
{
    public async Task<MessageDelivery> NotifyAsync(Guid ownerUserId, OwnerNoticeKind kind, IReadOnlyList<OwnerNoticeItem> items, CancellationToken cancellationToken = default)
    {
        EmailAddress? email = await emails.FindEmailAsync(ownerUserId, cancellationToken);
        if (email is null)
            return MessageDelivery.Unreachable;

        MessageDelivery delivery = await sender.DeliverAsync(email, options.Message(kind, items, stopTokens.For(ownerUserId, StoppableEmail.Reviews)), logger, cancellationToken);
        if (delivery == MessageDelivery.Sent)
            LogSent(logger, kind, items[0].PageId);

        return delivery;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Owner notice {Kind} sent about {PageId}.")]
    private static partial void LogSent(ILogger logger, OwnerNoticeKind kind, Guid pageId);
}

/// <summary>Development stand-in: writes the notice to the log instead of sending an email.</summary>
internal sealed partial class LogOwnerNoticeNotifier(
    IAccountEmailLookup emails,
    OwnerNoticeOptions options,
    AlertStopTokens stopTokens,
    ILogger<LogOwnerNoticeNotifier> logger) : IOwnerNoticeNotifier
{
    public async Task<MessageDelivery> NotifyAsync(Guid ownerUserId, OwnerNoticeKind kind, IReadOnlyList<OwnerNoticeItem> items, CancellationToken cancellationToken = default)
    {
        EmailAddress? email = await emails.FindEmailAsync(ownerUserId, cancellationToken);
        if (email is null)
            return MessageDelivery.Unreachable;

        LogNotice(logger, email.Value, options.Message(kind, items, stopTokens.For(ownerUserId, StoppableEmail.Reviews)).PlainText);
        return MessageDelivery.Sent;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: owner notice for {Email}: {Message}")]
    private static partial void LogNotice(ILogger logger, string email, string message);
}

/// <summary>Sends waiting notices on an interval inside the local sending window.</summary>
internal sealed partial class OwnerNoticeWorker(
    IServiceScopeFactory scopes,
    OwnerNoticeOptions options,
    SendingAllowance allowance,
    TimeProvider timeProvider,
    BackgroundWorkRuns runs,
    ILogger<OwnerNoticeWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "OwnerNotices";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.IntervalMinutes));

        do
        {
            int hour = StatisticsCalendar.LocalHour(timeProvider.GetUtcNow());
            if (hour >= options.WindowStartHour && hour < options.WindowEndHour)
                await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        // They wait for a later run: what is left of the day is for sign-in codes (ADR-0293).
        int maximum = Math.Min(options.MaximumNoticesPerRun, allowance.RoomForNotices);
        if (maximum == 0)
        {
            LogNoRoom(logger, allowance.SentLastHour, allowance.HourlyLimit, allowance.Sent, allowance.DailyLimit);
            return;
        }

        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AnnounceEndingPackagesUseCase>()
                .ExecuteAsync(options.MaximumNoticesPerRun, cancellationToken);

            SendOwnerNoticesUseCase useCase = scope.ServiceProvider.GetRequiredService<SendOwnerNoticesUseCase>();
            OwnerNoticeRun run = await useCase.ExecuteAsync(
                maximum,
                TimeSpan.FromHours(options.MaximumAgeHours),
                cancellationToken);

            if (run.Sent + run.Unreachable + run.Outdated + run.Expired + run.Deferred > 0)
                LogRun(logger, run.Sent, run.Unreachable, run.Outdated, run.Expired, run.Deferred);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Such as a database that does not answer: the next tick goes on.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Owner notices wait: the mailbox has sent {SentLastHour} messages in an hour (limit {HourlyLimit}) and {Sent} in a day (limit {DailyLimit}); 0 is no limit.")]
    private static partial void LogNoRoom(ILogger logger, int sentLastHour, int hourlyLimit, int sent, int dailyLimit);

    [LoggerMessage(Level = LogLevel.Information, Message = "Owner notices: {Sent} sent, {Unreachable} unreachable, {Outdated} outdated, {Expired} expired, {Deferred} wait again.")]
    private static partial void LogRun(ILogger logger, int sent, int unreachable, int outdated, int expired, int deferred);

    [LoggerMessage(Level = LogLevel.Error, Message = "Owner notice run failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class OwnerNoticeServiceCollectionExtensions
{
    internal static IServiceCollection AddOwnerNotices(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        OwnerNoticeOptions options =
            configuration.GetSection(OwnerNoticeOptions.SectionName).Get<OwnerNoticeOptions>() ?? new OwnerNoticeOptions();
        options.Validate();
        services.AddSingleton(options);
        services.AddUnlimitedAllowanceWithoutSender();

        if (!options.Enabled)
        {
            // The use-case assembly scan registers this too; without a notifier it fails Development's ValidateOnBuild.
            // Decisions still record notices, and those that wait too long expire once notices are enabled.
            services.RemoveAll<SendOwnerNoticesUseCase>();
            return services;
        }

        bool senderConfigured = services.Any(descriptor => descriptor.ServiceType == typeof(SmtpEmailSender));
        if (senderConfigured)
            services.AddScoped<IOwnerNoticeNotifier, EmailOwnerNoticeNotifier>();
        else if (environment.IsDevelopment())
            services.AddScoped<IOwnerNoticeNotifier, LogOwnerNoticeNotifier>();
        else
            throw new InvalidOperationException($"{OwnerNoticeOptions.SectionName} requires a mail server (Authentication:Email:OtpSender = Smtp).");

        services.AddScoped<SendOwnerNoticesUseCase>();
        services.AddSingleton<OwnerNoticeWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<OwnerNoticeWorker>());
        return services;
    }
}
