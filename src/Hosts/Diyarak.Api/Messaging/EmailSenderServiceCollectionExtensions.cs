using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Smtp;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.Messaging;

internal static class EmailSenderServiceCollectionExtensions
{
    /// <summary>Registers the mail server that takes codes, alerts and notices (ADR-0290). Settings are validated at startup.</summary>
    internal static IServiceCollection AddEmailSender(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        SmtpOptions options = Load(configuration, environment.IsDevelopment());
        services.AddSingleton(provider => new SendingAllowance(options.DailyLimit, options.HourlyLimit, provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(provider => new SmtpEmailSender(options, provider.GetRequiredService<SendingAllowance>()));
        services.AddSingleton<IMailAllowance, MailAllowance>();
        services.AddSingleton<IOtpSender>(provider => provider.GetRequiredService<SmtpEmailSender>());
        return services;
    }

    /// <summary>For parts that ask how much may still be sent, also where no mail server is set up.</summary>
    internal static void AddUnlimitedAllowanceWithoutSender(this IServiceCollection services) =>
        services.TryAddSingleton(new SendingAllowance(0, 0, TimeProvider.System));

    private sealed class MailAllowance(SendingAllowance allowance) : IMailAllowance
    {
        public MailAllowanceState Read() =>
            new(allowance.Sent, allowance.DailyLimit, allowance.SentLastHour, allowance.HourlyLimit, NoticesWait: allowance.RoomForNotices == 0);
    }

    internal static SmtpOptions Load(IConfiguration configuration, bool allowInsecure)
    {
        SmtpOptions options = configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>() ?? new SmtpOptions();
        options.Validate(allowInsecure);
        return options;
    }
}
