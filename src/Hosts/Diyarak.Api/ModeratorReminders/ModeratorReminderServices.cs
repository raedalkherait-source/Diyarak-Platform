using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Statistics;
using Diyarak.Platform.Messaging.Smtp;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.ModeratorReminders;

/// <summary>Configuration section <c>ModeratorReminders</c> (ADR-0207).</summary>
internal sealed class ModeratorReminderOptions
{
    public const string SectionName = "ModeratorReminders";

    /// <summary>Off by default, because it needs a mail server.</summary>
    public bool Enabled { get; init; }

    /// <summary>Local (Damascus) hours in which reminders may be sent, [start, end).</summary>
    public int WindowStartHour { get; init; } = 10;

    public int WindowEndHour { get; init; } = 21;

    /// <summary>Public portal URL used in the message, e.g. https://diyarak.app.</summary>
    public Uri? PortalUrl { get; init; }

    public void Validate()
    {
        if (!Enabled)
            return;

        if (WindowStartHour is < 0 or > 23 || WindowEndHour is < 1 or > 24 || WindowStartHour >= WindowEndHour)
            throw new InvalidOperationException($"{SectionName}: the sending window must satisfy 0 <= start < end <= 24.");

        if (PortalUrl is not { IsAbsoluteUri: true })
            throw new InvalidOperationException($"{SectionName}:PortalUrl must be an absolute URL.");
    }

    /// <summary>The page says what waits.</summary>
    internal EmailMessage Message(int waiting) =>
        new(
            string.Create(CultureInfo.InvariantCulture, $"ينتظر قرار المشرفين: {waiting}"),
            "تجد ما ينتظر في لوحة الإدارة:",
            new Uri(PortalUrl!, "/admin"));
}

internal sealed partial class EmailModeratorReminderSender(
    SmtpEmailSender sender,
    ModeratorReminderOptions options,
    ILogger<EmailModeratorReminderSender> logger) : IModeratorReminderSender
{
    public async Task<bool> SendAsync(EmailAddress email, int waiting, CancellationToken cancellationToken = default)
    {
        try
        {
            await sender.SendAsync(email, options.Message(waiting), cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailure(logger, exception);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A reminder to a moderator was not sent.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

/// <summary>Development stand-in: writes the reminder to the log instead of sending an email.</summary>
internal sealed partial class LogModeratorReminderSender(
    ModeratorReminderOptions options,
    ILogger<LogModeratorReminderSender> logger) : IModeratorReminderSender
{
    public Task<bool> SendAsync(EmailAddress email, int waiting, CancellationToken cancellationToken = default)
    {
        LogReminder(logger, email.Value, options.Message(waiting).Subject);
        return Task.FromResult(true);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: reminder for {Email}: {Message}")]
    private static partial void LogReminder(ILogger logger, string email, string message);
}

/// <summary>Looks every quarter of an hour inside the sending window. Safe on several instances: one of them takes the day.</summary>
internal sealed partial class ModeratorReminderWorker(
    IServiceScopeFactory scopes,
    ModeratorReminderOptions options,
    TimeProvider timeProvider,
    BackgroundWorkRuns runs,
    ILogger<ModeratorReminderWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "ModeratorReminders";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        int hour = StatisticsCalendar.LocalHour(timeProvider.GetUtcNow());
        if (hour < options.WindowStartHour || hour >= options.WindowEndHour)
            return;

        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<RemindModeratorsUseCase>().ExecuteAsync(cancellationToken) is { } run)
                LogRun(logger, run.Waiting, run.Sent, run.Failed);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Such as a database that does not answer: the next look tries again.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Moderator reminders: {Waiting} waiting, {Sent} sent, {Failed} failed.")]
    private static partial void LogRun(ILogger logger, int waiting, int sent, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Moderator reminder run failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class ModeratorReminderServiceCollectionExtensions
{
    internal static IServiceCollection AddModeratorReminders(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ModeratorReminderOptions options =
            configuration.GetSection(ModeratorReminderOptions.SectionName).Get<ModeratorReminderOptions>() ?? new ModeratorReminderOptions();
        options.Validate();

        // The use-case assembly scan registers this too; without a sender it fails Development's ValidateOnBuild.
        services.RemoveAll<RemindModeratorsUseCase>();
        if (!options.Enabled)
            return services;

        services.AddSingleton(options);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(SmtpEmailSender)))
            services.AddScoped<IModeratorReminderSender, EmailModeratorReminderSender>();
        else if (environment.IsDevelopment())
            services.AddScoped<IModeratorReminderSender, LogModeratorReminderSender>();
        else
            throw new InvalidOperationException($"{ModeratorReminderOptions.SectionName} requires a mail server (Authentication:Email:OtpSender = Smtp).");

        services.AddScoped<RemindModeratorsUseCase>();
        services.AddSingleton<ModeratorReminderWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<ModeratorReminderWorker>());
        return services;
    }
}
