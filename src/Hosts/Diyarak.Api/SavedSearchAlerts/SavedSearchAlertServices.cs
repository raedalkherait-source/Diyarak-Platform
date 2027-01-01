using System.Security.Cryptography;
using Diyarak.Api.Authentication.Email;
using Diyarak.Api.Market;
using Diyarak.Api.Messaging;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Platform.Messaging.Smtp;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.SavedSearchAlerts;

/// <summary>Configuration section <c>SavedSearchAlerts</c> (ADR-0070).</summary>
internal sealed class SavedSearchAlertOptions
{
    public const string SectionName = "SavedSearchAlerts";

    /// <summary>Off by default, because it needs a mail server.</summary>
    public bool Enabled { get; init; }

    /// <summary>Local (Damascus) hours in which alerts may be sent, [start, end).</summary>
    public int WindowStartHour { get; init; } = 10;

    public int WindowEndHour { get; init; } = 20;

    public int IntervalMinutes { get; init; } = 60;

    /// <summary>Upper bound of messages per run, so a fault does not empty the mailbox's allowance.</summary>
    public int MaximumUsersPerRun { get; init; } = 200;

    /// <summary>Public portal URL used in the message, e.g. https://diyarak.app.</summary>
    public Uri? PortalUrl { get; init; }

    public void Validate()
    {
        if (!Enabled)
            return;

        if (WindowStartHour is < 0 or > 23 || WindowEndHour is < 1 or > 24 || WindowStartHour >= WindowEndHour)
            throw new InvalidOperationException($"{SectionName}: the sending window must satisfy 0 <= start < end <= 24.");

        if (IntervalMinutes is < 5 or > 1440 || MaximumUsersPerRun is < 1 or > 10_000)
            throw new InvalidOperationException($"{SectionName}: IntervalMinutes must be 5-1440 and MaximumUsersPerRun 1-10000.");

        if (PortalUrl is not { IsAbsoluteUri: true })
            throw new InvalidOperationException($"{SectionName}:PortalUrl must be an absolute URL.");
    }

    internal EmailMessage Message(int count, string stopToken) =>
        new(
            $"{NewListingsPhrase(count)} عمليات بحثك المحفوظة",
            "تجد الجديد في صفحة عمليات بحثك المحفوظة، ومنها تختار أي بحث تصلك تنبيهاته:",
            new Uri(PortalUrl!, "/my/searches"),
            Stop: new EmailStop(new Uri(PortalUrl!, $"/alerts/stop?t={stopToken}"), new Uri(PortalUrl!, $"/api/alerts/stop?t={stopToken}")));

    /// <summary>
    /// The count with the noun and verb forms Arabic uses for it: singular, dual, plural for 3 to 10,
    /// and the singular accusative from 11, which also reads right for the "+99" cap.
    /// </summary>
    internal static string NewListingsPhrase(int count) => count switch
    {
        1 => "إعلان جديد واحد يطابق",
        2 => "إعلانان جديدان يطابقان",
        >= 3 and <= 10 => $"{count.ToString(System.Globalization.CultureInfo.InvariantCulture)} إعلانات جديدة تطابق",
        >= SavedSearchErrors.NewListingCountCap => "+99 إعلاناً جديداً يطابق",
        _ => $"{count.ToString(System.Globalization.CultureInfo.InvariantCulture)} إعلاناً جديداً يطابق",
    };
}

/// <summary>Sends alerts as email to the user's address.</summary>
internal sealed partial class EmailSavedSearchAlertNotifier(
    IAccountEmailLookup emails,
    SmtpEmailSender sender,
    SavedSearchAlertOptions options,
    AlertStopTokens stopTokens,
    ILogger<EmailSavedSearchAlertNotifier> logger) : ISavedSearchAlertNotifier
{
    public async Task<MessageDelivery> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default)
    {
        EmailAddress? email = await emails.FindEmailAsync(userId, cancellationToken);
        if (email is null)
            return MessageDelivery.Unreachable;

        MessageDelivery delivery = await sender.DeliverAsync(email, options.Message(newListingCount, stopTokens.For(userId)), logger, cancellationToken);
        if (delivery == MessageDelivery.Sent)
            LogSent(logger, userId, newListingCount);

        return delivery;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Saved-search alert sent to user {UserId} for {Count} listings.")]
    private static partial void LogSent(ILogger logger, Guid userId, int count);
}

/// <summary>Development stand-in: writes the alert to the log instead of sending an email.</summary>
internal sealed partial class LogSavedSearchAlertNotifier(
    IAccountEmailLookup emails,
    SavedSearchAlertOptions options,
    AlertStopTokens stopTokens,
    ILogger<LogSavedSearchAlertNotifier> logger) : ISavedSearchAlertNotifier
{
    public async Task<MessageDelivery> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default)
    {
        EmailAddress? email = await emails.FindEmailAsync(userId, cancellationToken);
        if (email is null)
            return MessageDelivery.Unreachable;

        LogAlert(logger, email.Value, options.Message(newListingCount, stopTokens.For(userId)).PlainText);
        return MessageDelivery.Sent;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: saved-search alert for {Email}: {Message}")]
    private static partial void LogAlert(ILogger logger, string email, string message);
}

/// <summary>Runs alert batches on an interval inside the local sending window.</summary>
internal sealed partial class SavedSearchAlertWorker(
    IServiceScopeFactory scopes,
    SavedSearchAlertOptions options,
    SendingAllowance allowance,
    TimeProvider timeProvider,
    BackgroundWorkRuns runs,
    ILogger<SavedSearchAlertWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "SavedSearchAlerts";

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
        // They wait for a later run: what is left of the day is for sign-in codes (ADR-0293).
        int maximum = Math.Min(options.MaximumUsersPerRun, allowance.RoomForAlerts);
        if (maximum == 0)
        {
            LogNoRoom(logger, allowance.SentLastHour, allowance.HourlyLimit, allowance.Sent, allowance.DailyLimit);
            return;
        }

        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            SendSavedSearchAlertsUseCase useCase = scope.ServiceProvider.GetRequiredService<SendSavedSearchAlertsUseCase>();
            SavedSearchAlertRun run = await useCase.ExecuteAsync(
                MarketSavedSearchEndpointRouteBuilderExtensions.Parse,
                maximum,
                cancellationToken);

            if (run.UsersChecked > 0)
                LogRun(logger, run.UsersChecked, run.AlertsSent, run.Deferred);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Such as a database that does not answer: the next tick goes on.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Saved-search alerts wait: the mailbox has sent {SentLastHour} messages in an hour (limit {HourlyLimit}) and {Sent} in a day (limit {DailyLimit}); 0 is no limit.")]
    private static partial void LogNoRoom(ILogger logger, int sentLastHour, int hourlyLimit, int sent, int dailyLimit);

    [LoggerMessage(Level = LogLevel.Information, Message = "Saved-search alerts: {Checked} users checked, {Sent} alerts sent, {Deferred} wait again.")]
    private static partial void LogRun(ILogger logger, int @checked, int sent, int deferred);

    [LoggerMessage(Level = LogLevel.Error, Message = "Saved-search alert run failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class SavedSearchAlertServiceCollectionExtensions
{
    internal static IServiceCollection AddSavedSearchAlerts(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        SavedSearchAlertOptions options =
            configuration.GetSection(SavedSearchAlertOptions.SectionName).Get<SavedSearchAlertOptions>() ?? new SavedSearchAlertOptions();
        options.Validate();
        services.AddSingleton(options);
        services.AddUnlimitedAllowanceWithoutSender();
        // Also where alerts are off: links in earlier messages still answer. Without sign-in there is no key, and no link either.
        services.AddSingleton(provider => new AlertStopTokens(
            provider.GetService<EmailAuthenticationOptions>()?.SigningKeyBytes is { Length: > 0 } key ? key : RandomNumberGenerator.GetBytes(32)));

        if (!options.Enabled)
        {
            // The use-case assembly scan registers this too; without a notifier it fails Development's ValidateOnBuild.
            services.RemoveAll<SendSavedSearchAlertsUseCase>();
            return services;
        }

        bool senderConfigured = services.Any(descriptor => descriptor.ServiceType == typeof(SmtpEmailSender));
        if (senderConfigured)
            services.AddScoped<ISavedSearchAlertNotifier, EmailSavedSearchAlertNotifier>();
        else if (environment.IsDevelopment())
            services.AddScoped<ISavedSearchAlertNotifier, LogSavedSearchAlertNotifier>();
        else
            throw new InvalidOperationException($"{SavedSearchAlertOptions.SectionName} requires a mail server (Authentication:Email:OtpSender = Smtp).");

        services.AddScoped<SendSavedSearchAlertsUseCase>();
        services.AddSingleton<SavedSearchAlertWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<SavedSearchAlertWorker>());
        return services;
    }
}
