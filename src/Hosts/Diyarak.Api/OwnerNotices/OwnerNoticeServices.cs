using System.Globalization;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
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
    /// The message for a decision, with a link to the owner's page that shows it: the listing page,
    /// with the note and the review request button; the agency page, with the verification status and
    /// any rejection reason; or the listings page, with the active package and quota. A payment is shown
    /// on the page of the listing it was for (ADR-0115). Notes are not
    /// sent: they can be long, and the page has them. A message about several listings leads to the list
    /// of those that wait for the owner (ADR-0163).
    /// </summary>
    internal EmailMessage Message(OwnerNoticeKind kind, Guid pageId, int count = 1)
    {
        (string subject, string text, string path) = kind switch
        {
            OwnerNoticeKind.ListingSuspended => ("أوقفنا إعلانك", "أوقفت الإدارة إعلانك. تجد السبب وزر طلب المراجعة في صفحته:", ListingPath(pageId)),
            OwnerNoticeKind.ListingKeptSuspended => ("راجعنا إعلانك وبقي موقوفاً", "راجعت الإدارة إعلانك وأبقته موقوفاً. تجد السبب الجديد في صفحته:", ListingPath(pageId)),
            OwnerNoticeKind.ListingReinstated => ("راجعنا إعلانك وأعدنا نشره", "راجعت الإدارة إعلانك وأعادت نشره:", ListingPath(pageId)),
            OwnerNoticeKind.ListingApproved => ("وافقنا على إعلانك ونشرناه", "وافقت الإدارة على إعلانك ونشرته، ويظهر الآن للزوار:", ListingPath(pageId)),
            OwnerNoticeKind.ListingRejected => ("لم نوافق على إعلانك", "لم توافق الإدارة على إعلانك. تجد السبب في صفحته. صحّحه وأرسله مجدداً:", ListingPath(pageId)),
            OwnerNoticeKind.ListingExpired when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"أوقفنا مؤقتاً عرض إعلانات لم تؤكدها، عددها {count}"), "إن كان بعضها متاحاً فأعد تفعيله:", WaitingListingsPath),
            OwnerNoticeKind.ListingConfirmationRequested when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"إعلانات تحتاج تأكيدك: {count}"), "أكّد المتاح منها خلال أسبوع، وإلا أوقفنا عرضه مؤقتاً:", WaitingListingsPath),
            OwnerNoticeKind.ListingExpired => ("أوقفنا عرض إعلانك مؤقتاً", "لم تؤكد أن إعلانك ما زال متاحاً، فأوقفنا عرضه مؤقتاً. إن كان متاحاً فأعد تفعيله:", ListingPath(pageId)),
            OwnerNoticeKind.ListingConfirmationRequested => ("أما زال إعلانك متاحاً؟", "أكّد أنه متاح خلال أسبوع، وإلا أوقفنا عرضه مؤقتاً:", ListingPath(pageId)),
            OwnerNoticeKind.AgencyVerified => ("وثّقنا مكتبك العقاري", "وثّقت الإدارة مكتبك العقاري:", "/my/agency"),
            OwnerNoticeKind.AgencyRejected => ("لم نوثّق مكتبك", "لم توثّق الإدارة مكتبك. تجد السبب في صفحته:", "/my/agency"),
            OwnerNoticeKind.AgencyPackageAssigned => ("فعّلنا باقة جديدة لمكتبك", "فعّلت الإدارة باقة جديدة لمكتبك:", "/my"),
            OwnerNoticeKind.AgencyPackageRevoked => ("ألغينا باقة لمكتبك", "ألغت الإدارة باقة لمكتبك. تجد حصتك الآن هنا:", "/my"),
            OwnerNoticeKind.AgencyPackageEnding => ("تنتهي باقة مكتبك قريباً", "تنتهي باقة مكتبك قريباً. تجد التفاصيل هنا:", "/my"),
            OwnerNoticeKind.ProjectSuspended => ("أوقفنا أحد مشاريعك", "أوقفت الإدارة أحد مشاريعك. تجد السبب هنا:", "/my/projects"),
            OwnerNoticeKind.ProjectKeptSuspended => ("راجعنا مشروعك وبقي موقوفاً", "راجعت الإدارة مشروعك وأبقته موقوفاً. تجد السبب هنا:", "/my/projects"),
            OwnerNoticeKind.ProjectReinstated => ("راجعنا مشروعك وأعدنا نشره", "راجعت الإدارة مشروعك وأعادت نشره:", "/my/projects"),
            OwnerNoticeKind.ProjectApproved => ("وافقنا على مشروعك ونشرناه", "وافقت الإدارة على مشروعك ونشرته، ويظهر الآن للزوار:", "/my/projects"),
            OwnerNoticeKind.ProjectRejected => ("لم نوافق على مشروعك", "لم توافق الإدارة على مشروعك. تجد السبب هنا:", "/my/projects"),
            OwnerNoticeKind.ContractorSuspended => ("أوقفنا ملفك كمقاول", "أوقفت الإدارة ملفك كمقاول. تجد السبب هنا:", "/my/contractor"),
            OwnerNoticeKind.ContractorKeptSuspended => ("راجعنا ملفك وبقي موقوفاً", "راجعت الإدارة ملفك كمقاول وأبقته موقوفاً. تجد السبب هنا:", "/my/contractor"),
            OwnerNoticeKind.ContractorReinstated => ("راجعنا ملفك وأعدنا نشره", "راجعت الإدارة ملفك كمقاول وأعادت نشره:", "/my/contractor"),
            OwnerNoticeKind.ContractorApproved => ("وافقنا على ملفك ونشرناه", "وافقت الإدارة على ملفك كمقاول ونشرته، ويظهر الآن للزوار:", "/my/contractor"),
            OwnerNoticeKind.ContractorRejected => ("لم نوافق على ملفك", "لم توافق الإدارة على ملفك كمقاول. تجد السبب هنا:", "/my/contractor"),
            OwnerNoticeKind.AgencySuspended => ("أوقفنا صفحة مكتبك", "أوقفت الإدارة صفحة مكتبك. تجد السبب هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyKeptSuspended => ("راجعنا مكتبك وبقي موقوفاً", "راجعت الإدارة مكتبك وأبقته موقوفاً. تجد السبب هنا:", "/my/agency"),
            OwnerNoticeKind.AgencyReinstated => ("راجعنا مكتبك وأعدنا إظهاره", "راجعت الإدارة مكتبك وأعادت إظهار صفحته:", "/my/agency"),
            OwnerNoticeKind.AgencyApproved => ("وافقنا على اسم مكتبك", "وافقت الإدارة على اسم مكتبك، وتظهر صفحته الآن للزوار:", "/my/agency"),
            OwnerNoticeKind.PaymentConfirmed => ("أكّدنا دفعتك وميّزنا إعلانك", "أكّدت الإدارة دفعتك وميّزت إعلانك. تجد تاريخ انتهاء التمييز في صفحته:", ListingPath(pageId)),
            OwnerNoticeKind.PaymentRejected => ("لم نؤكد دفعتك", "لم تؤكد الإدارة دفعتك لتمييز إعلانك. تجد السبب في صفحته:", ListingPath(pageId)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        return new EmailMessage(subject, text, new Uri(PortalUrl!, path));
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
    ILogger<EmailOwnerNoticeNotifier> logger) : IOwnerNoticeNotifier
{
    public async Task<bool> NotifyAsync(Guid ownerUserId, Guid pageId, OwnerNoticeKind kind, int count, CancellationToken cancellationToken = default)
    {
        EmailAddress? email = await emails.FindEmailAsync(ownerUserId, cancellationToken);
        if (email is null)
            return false;

        await sender.SendAsync(email, options.Message(kind, pageId, count), cancellationToken);
        LogSent(logger, kind, pageId);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Owner notice {Kind} sent about {PageId}.")]
    private static partial void LogSent(ILogger logger, OwnerNoticeKind kind, Guid pageId);
}

/// <summary>Development stand-in: writes the notice to the log instead of sending an email.</summary>
internal sealed partial class LogOwnerNoticeNotifier(
    IAccountEmailLookup emails,
    OwnerNoticeOptions options,
    ILogger<LogOwnerNoticeNotifier> logger) : IOwnerNoticeNotifier
{
    public async Task<bool> NotifyAsync(Guid ownerUserId, Guid pageId, OwnerNoticeKind kind, int count, CancellationToken cancellationToken = default)
    {
        EmailAddress? email = await emails.FindEmailAsync(ownerUserId, cancellationToken);
        if (email is null)
            return false;

        LogNotice(logger, email.Value, options.Message(kind, pageId, count).PlainText);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: owner notice for {Email}: {Message}")]
    private static partial void LogNotice(ILogger logger, string email, string message);
}

/// <summary>Sends waiting notices on an interval inside the local sending window.</summary>
internal sealed partial class OwnerNoticeWorker(
    IServiceScopeFactory scopes,
    OwnerNoticeOptions options,
    TimeProvider timeProvider,
    ILogger<OwnerNoticeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.IntervalMinutes));

        do
        {
            int hour = Diyarak.Market.Application.Statistics.StatisticsCalendar.LocalHour(timeProvider.GetUtcNow());
            if (hour >= options.WindowStartHour && hour < options.WindowEndHour)
                await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AnnounceEndingPackagesUseCase>()
                .ExecuteAsync(options.MaximumNoticesPerRun, cancellationToken);

            SendOwnerNoticesUseCase useCase = scope.ServiceProvider.GetRequiredService<SendOwnerNoticesUseCase>();
            OwnerNoticeRun run = await useCase.ExecuteAsync(
                options.MaximumNoticesPerRun,
                TimeSpan.FromHours(options.MaximumAgeHours),
                cancellationToken);

            if (run.Sent + run.Unreachable + run.Outdated + run.Expired > 0)
                LogRun(logger, run.Sent, run.Unreachable, run.Outdated, run.Expired);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed run (mail server or database outage) is retried on the next tick.
            LogFailure(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Owner notices: {Sent} sent, {Unreachable} unreachable, {Outdated} outdated, {Expired} expired.")]
    private static partial void LogRun(ILogger logger, int sent, int unreachable, int outdated, int expired);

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
