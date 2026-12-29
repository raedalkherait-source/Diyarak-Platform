using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Http;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.Messaging;

internal static class SmsGatewayServiceCollectionExtensions
{
    /// <summary>Optional second provider, described like the primary (ADR-0106).</summary>
    internal const string FallbackSectionName = "Messaging:Sms:HttpFallback";

    /// <summary>
    /// Registers the primary SMS provider (ADR-0059) and, when its section exists, the fallback.
    /// Settings are validated at startup.
    /// </summary>
    internal static IServiceCollection AddSmsGateway(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        bool allowInsecureHttp = environment.IsDevelopment();
        List<SmsProvider> providers = [Load(configuration, HttpSmsGatewayOptions.SectionName, allowInsecureHttp)];
        if (configuration.GetSection(FallbackSectionName).Exists())
            providers.Add(Load(configuration, FallbackSectionName, allowInsecureHttp));

        foreach (SmsProvider provider in providers)
        {
            // No automatic retries: a provider that answered with an error may still have sent the
            // message, and every retry can be another paid SMS. The fallback is the retry (ADR-0106).
            services.AddHttpClient(provider.ClientName);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(
            serviceProvider => new SmsGateway(
                providers,
                serviceProvider.GetRequiredService<IHttpClientFactory>(),
                serviceProvider.GetRequiredService<TimeProvider>(),
                serviceProvider.GetRequiredService<ILogger<SmsGateway>>()));
        services.AddSingleton<IOtpSender>(serviceProvider => serviceProvider.GetRequiredService<SmsGateway>());
        return services;
    }

    internal static SmsProvider Load(IConfiguration configuration, string section, bool allowInsecureHttp)
    {
        HttpSmsGatewayOptions options =
            configuration.GetSection(section).Get<HttpSmsGatewayOptions>() ?? new HttpSmsGatewayOptions();
        options.Validate(allowInsecureHttp, section);
        return new SmsProvider(section, options);
    }
}
