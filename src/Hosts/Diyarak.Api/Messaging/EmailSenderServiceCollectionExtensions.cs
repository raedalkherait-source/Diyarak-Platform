using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Smtp;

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

        services.AddSingleton(new SmtpEmailSender(Load(configuration, environment.IsDevelopment())));
        services.AddSingleton<IOtpSender>(provider => provider.GetRequiredService<SmtpEmailSender>());
        return services;
    }

    internal static SmtpOptions Load(IConfiguration configuration, bool allowInsecure)
    {
        SmtpOptions options = configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>() ?? new SmtpOptions();
        options.Validate(allowInsecure);
        return options;
    }
}
