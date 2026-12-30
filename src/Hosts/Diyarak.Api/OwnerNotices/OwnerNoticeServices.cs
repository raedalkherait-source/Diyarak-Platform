using System.Globalization;
using Diyarak.Api.Messaging;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.OwnerNotices;

/// <summary>Configuration section <c>OwnerNotices</c> (ADR-0094, ADR-0096).</summary>
internal sealed class OwnerNoticeOptions
{
    public const string SectionName = "OwnerNotices";

    /// <summary>Off by default: every notice is a paid SMS.</summary>
    public bool Enabled { get; init; }

    /// <summary>Local (Damascus) hours in which notices may be sent, [start, end).</summary>
    public int WindowStartHour { get; init; } = 9;

    public int WindowEndHour { get; init; } = 21;

    public int IntervalMinutes { get; init; } = 15;

    /// <summary>Upper bound of messages per run, capping cost if something goes wrong.</summary>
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
    /// Providers charge by part: 70 letters, or 67 each when there are several. The address of a listing
    /// takes 68, so a message with one has two parts, and every other message to one page has one (ADR-0288).
    /// </summary>
    internal string Message(OwnerNoticeKind kind, Guid pageId, int count = 1)
    {
        (string text, string path) = kind switch
        {
            OwnerNoticeKind.ListingSuspended => ("ديارك: أوقفت الإدارة إعلانك. السبب وطلب المراجعة في صفحته:", ListingPath(pageId)),
            OwnerNoticeKind.ListingKeptSuspended => ("ديارك: راجعت الإدارة إعلانك وأبقته موقوفاً. السبب الجديد:", ListingPath(pageId)),
            OwnerNoticeKind.ListingReinstated => ("ديارك: راجعت الإدارة إعلانك وأعادت نشره.", ListingPath(pageId)),
            OwnerNoticeKind.ListingApproved => ("ديارك: وافقت الإدارة على إعلانك ونشرته، ويظهر الآن للزوار.", ListingPath(pageId)),
            OwnerNoticeKind.ListingRejected => ("ديارك: لم توافق الإدارة على إعلانك. صحّحه وأرسله مجدداً. السبب:", ListingPath(pageId)),
            OwnerNoticeKind.ListingExpired when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"ديارك: أوقفنا مؤقتاً عرض إعلانات لم تؤكدها، عددها {count}. أعد تفعيل المتاح:"), WaitingListingsPath),
            OwnerNoticeKind.ListingConfirmationRequested when count > 1 => (string.Create(CultureInfo.InvariantCulture, $"ديارك: إعلانات تحتاج تأكيدك: {count}. أكّد المتاح خلال أسبوع وإلا أوقفنا عرضها:"), WaitingListingsPath),
            OwnerNoticeKind.ListingExpired => ("ديارك: أوقفنا عرض إعلانك مؤقتاً. إن كان متاحاً فأعد تفعيله:", ListingPath(pageId)),
            OwnerNoticeKind.ListingConfirmationRequested => ("ديارك: أما زال إعلانك متاحاً؟ أكّد خلال أسبوع وإلا أوقفنا عرضه:", ListingPath(pageId)),
            OwnerNoticeKind.AgencyVerified => ("ديارك: وثّقت الإدارة مكتبك العقاري.", "/my/agency"),
            OwnerNoticeKind.AgencyRejected => ("ديارك: لم يُوثّق مكتبك. السبب في صفحته:", "/my/agency"),
            OwnerNoticeKind.AgencyPackageAssigned => ("ديارك: فعّلت الإدارة باقة جديدة لمكتبك:", "/my"),
            OwnerNoticeKind.AgencyPackageRevoked => ("ديارك: ألغت الإدارة باقة لمكتبك. حصتك الآن:", "/my"),
            OwnerNoticeKind.AgencyPackageEnding => ("ديارك: تنتهي باقة مكتبك قريباً. التفاصيل:", "/my"),
            OwnerNoticeKind.ProjectSuspended => ("ديارك: أوقفنا أحد مشاريعك. السبب:", "/my/projects"),
            OwnerNoticeKind.ProjectKeptSuspended => ("ديارك: راجعنا مشروعك وبقي موقوفاً:", "/my/projects"),
            OwnerNoticeKind.ProjectReinstated => ("ديارك: راجعنا مشروعك وأعدنا نشره.", "/my/projects"),
            OwnerNoticeKind.ProjectApproved => ("ديارك: وافقنا على مشروعك ونشرناه.", "/my/projects"),
            OwnerNoticeKind.ProjectRejected => ("ديارك: لم نوافق على مشروعك. السبب:", "/my/projects"),
            OwnerNoticeKind.ContractorSuspended => ("ديارك: أوقفنا ملفك كمقاول. السبب:", "/my/contractor"),
            OwnerNoticeKind.ContractorKeptSuspended => ("ديارك: راجعنا ملفك وبقي موقوفاً:", "/my/contractor"),
            OwnerNoticeKind.ContractorReinstated => ("ديارك: راجعنا ملفك وأعدنا نشره.", "/my/contractor"),
            OwnerNoticeKind.ContractorApproved => ("ديارك: وافقنا على ملفك ونشرناه.", "/my/contractor"),
            OwnerNoticeKind.ContractorRejected => ("ديارك: لم نوافق على ملفك. السبب:", "/my/contractor"),
            OwnerNoticeKind.AgencySuspended => ("ديارك: أوقفنا صفحة مكتبك. السبب:", "/my/agency"),
            OwnerNoticeKind.AgencyKeptSuspended => ("ديارك: راجعنا مكتبك وبقي موقوفاً:", "/my/agency"),
            OwnerNoticeKind.AgencyReinstated => ("ديارك: راجعنا مكتبك وأعدنا إظهاره.", "/my/agency"),
            OwnerNoticeKind.AgencyApproved => ("ديارك: وافقنا على اسم مكتبك.", "/my/agency"),
            OwnerNoticeKind.PaymentConfirmed => ("ديارك: أكّدت الإدارة دفعتك وميّزت إعلانك. تاريخ الانتهاء:", ListingPath(pageId)),
            OwnerNoticeKind.PaymentRejected => ("ديارك: لم تؤكد الإدارة دفعتك لتمييز إعلانك. السبب:", ListingPath(pageId)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        return $"{text}\n{new Uri(PortalUrl!, path)}";
    }

    private const string WaitingListingsPath = "/my?status=AwaitingConfirmation";

    private static string ListingPath(Guid listingId) =>
        string.Create(CultureInfo.InvariantCulture, $"/my/listings/{listingId:D}");
}

/// <summary>Sends notices as SMS through the configured HTTP gateway to the owner's verified phone.</summary>
internal sealed partial class SmsOwnerNoticeNotifier(
    IPublisherPhoneLookup phones,
    SmsGateway gateway,
    OwnerNoticeOptions options,
    ILogger<SmsOwnerNoticeNotifier> logger) : IOwnerNoticeNotifier
{
    public async Task<bool> NotifyAsync(Guid ownerUserId, Guid pageId, OwnerNoticeKind kind, int count, CancellationToken cancellationToken = default)
    {
        PhoneNumber? phone = await phones.FindVerifiedPhoneAsync(ownerUserId, cancellationToken);
        if (phone is null)
            return false;

        await gateway.SendTextAsync(phone, options.Message(kind, pageId, count), cancellationToken);
        LogSent(logger, kind, pageId);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Owner notice {Kind} sent about {PageId}.")]
    private static partial void LogSent(ILogger logger, OwnerNoticeKind kind, Guid pageId);
}

/// <summary>Development stand-in: writes the notice to the log instead of sending an SMS.</summary>
internal sealed partial class LogOwnerNoticeNotifier(
    IPublisherPhoneLookup phones,
    OwnerNoticeOptions options,
    ILogger<LogOwnerNoticeNotifier> logger) : IOwnerNoticeNotifier
{
    public async Task<bool> NotifyAsync(Guid ownerUserId, Guid pageId, OwnerNoticeKind kind, int count, CancellationToken cancellationToken = default)
    {
        PhoneNumber? phone = await phones.FindVerifiedPhoneAsync(ownerUserId, cancellationToken);
        if (phone is null)
            return false;

        LogNotice(logger, phone.Value, options.Message(kind, pageId, count));
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: owner notice for {Phone}: {Message}")]
    private static partial void LogNotice(ILogger logger, string phone, string message);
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
            // A failed run (gateway or database outage) is retried on the next tick.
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

        bool gatewayConfigured = services.Any(descriptor => descriptor.ServiceType == typeof(SmsGateway));
        if (gatewayConfigured)
            services.AddScoped<IOwnerNoticeNotifier, SmsOwnerNoticeNotifier>();
        else if (environment.IsDevelopment())
            services.AddScoped<IOwnerNoticeNotifier, LogOwnerNoticeNotifier>();
        else
            throw new InvalidOperationException($"{OwnerNoticeOptions.SectionName} requires the HTTP SMS gateway (Authentication:Phone:OtpSender = HttpGateway).");

        services.AddScoped<SendOwnerNoticesUseCase>();
        services.AddSingleton<OwnerNoticeWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<OwnerNoticeWorker>());
        return services;
    }
}
