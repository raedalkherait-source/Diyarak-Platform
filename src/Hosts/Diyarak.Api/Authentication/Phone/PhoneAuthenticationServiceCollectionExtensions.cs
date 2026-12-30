using Diyarak.Api.Market;
using Diyarak.Api.Messaging;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Diyarak.Api.Authentication.Phone;

internal static class PhoneAuthenticationServiceCollectionExtensions
{
    internal const string PhoneScheme = "PhoneJwt";

    internal const string SelectorScheme = "DiyarakBearer";

    /// <summary>
    /// Registers phone sign-in and validation of platform-issued tokens. When external OIDC is
    /// also enabled, a policy scheme routes each bearer token by its unvalidated <c>iss</c>;
    /// the selected scheme then fully validates it.
    /// </summary>
    internal static PhoneAuthenticationOptions AddPhoneAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);

        PhoneAuthenticationOptions settings =
            PhoneAuthenticationOptions.Load(configuration, environment);

        // The use cases are registered either way.
        services.AddSingleton(new SignInCodeBudget(settings.UnusedNewNumberCodesPerHour, settings.UnusedNewNumberCodesPerDay));
        services.AddSingleton<IReservedPhoneNumbers, AdministratorPhoneNumbers>();

        if (!settings.Enabled)
        {
            services.AddSingleton<IPhoneCodes, NoPhoneCodes>();
            return settings;
        }

        services.AddScoped<IPhoneCodes, ContractorPhoneCodes>();

        bool oidcEnabled = configuration.GetValue<bool>(
            $"{OidcAuthenticationOptions.SectionName}:Enabled");

        services.AddSingleton(settings);
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        if (settings.OtpSender == PhoneAuthenticationOptions.HttpGatewaySender)
        {
            // The gateway also sends saved-search alerts (ADR-0070) and owner notices (ADR-0094).
            services.AddSmsGateway(configuration, environment);
            services.AddSingleton<IPhoneChangeNotifier, SmsPhoneChangeNotifier>();
            services.AddSingleton<IAccountTransferNotifier, SmsPhoneChangeNotifier>();
        }
        else
        {
            services.AddSingleton<IOtpSender, DevelopmentLogOtpSender>();
            services.AddSingleton<IPhoneChangeNotifier, LogPhoneChangeNotifier>();
            services.AddSingleton<IAccountTransferNotifier, LogPhoneChangeNotifier>();
        }
        services.AddScoped<RequestPhoneVerificationUseCase>();
        services.AddScoped<VerifyPhoneUseCase>();
        services.AddScoped<ConfirmPhoneUseCase>();
        services.AddScoped<GetMyPhoneUseCase>();
        services.AddScoped<SendPhoneChangeCodeUseCase>();
        services.AddScoped<ChangePhoneUseCase>();
        services.AddScoped<RefreshSessionUseCase>();
        services.AddScoped<RevokeSessionUseCase>();
        services.AddScoped<RevokeAllSessionsUseCase>();

        AuthenticationBuilder authentication = services.AddAuthentication();

        authentication.AddJwtBearer(
            PhoneScheme,
            options =>
            {
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.TokenValidationParameters =
                    new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = settings.Issuer,
                        ValidateAudience = true,
                        ValidAudience = settings.Audience,
                        ValidateLifetime = true,
                        RequireExpirationTime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = JwtAccessTokenIssuer.CreateSigningKey(settings),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        RequireSignedTokens = true,
                        ValidTypes = ["at+jwt"],
                        ClockSkew = TimeSpan.FromMinutes(1),
                    };
            });

        if (oidcEnabled)
        {
            authentication.AddPolicyScheme(
                SelectorScheme,
                displayName: null,
                options =>
                {
                    options.ForwardDefaultSelector = context =>
                        IsPlatformToken(context, settings.Issuer)
                            ? PhoneScheme
                            : JwtBearerDefaults.AuthenticationScheme;
                });
        }

        string defaultScheme = oidcEnabled ? SelectorScheme : PhoneScheme;

        services.Configure<AuthenticationOptions>(
            options =>
            {
                options.DefaultScheme = defaultScheme;
                options.DefaultAuthenticateScheme = defaultScheme;
                options.DefaultChallengeScheme = defaultScheme;
            });

        return settings;
    }

    private static bool IsPlatformToken(HttpContext context, string platformIssuer)
    {
        string? authorization = context.Request.Headers.Authorization;

        if (authorization is null ||
            !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string token = authorization["Bearer ".Length..].Trim();
        var handler = new JsonWebTokenHandler();

        if (!handler.CanReadToken(token))
            return false;

        try
        {
            return string.Equals(
                handler.ReadJsonWebToken(token).Issuer,
                platformIssuer,
                StringComparison.Ordinal);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
