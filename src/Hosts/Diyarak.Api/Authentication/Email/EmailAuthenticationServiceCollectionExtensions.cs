using Diyarak.Api.Messaging;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Diyarak.Api.Authentication.Email;

internal static class EmailAuthenticationServiceCollectionExtensions
{
    internal const string EmailScheme = "EmailJwt";

    internal const string SelectorScheme = "DiyarakBearer";

    /// <summary>
    /// Registers email sign-in and validation of platform-issued tokens. When external OIDC is
    /// also enabled, a policy scheme routes each bearer token by its unvalidated <c>iss</c>;
    /// the selected scheme then fully validates it.
    /// </summary>
    internal static EmailAuthenticationOptions AddEmailAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);

        EmailAuthenticationOptions settings =
            EmailAuthenticationOptions.Load(configuration, environment);

        // The use cases are registered either way.
        int hourlyLimit = settings is { Enabled: true, OtpSender: EmailAuthenticationOptions.SmtpSender }
            ? EmailSenderServiceCollectionExtensions.Load(configuration, environment.IsDevelopment()).HourlyLimit
            : 0;
        services.AddSingleton(SignInCodeBudget.Within(settings.UnusedNewAddressCodesPerHour, hourlyLimit));
        services.AddSingleton<IReservedEmails, AdministratorEmails>();

        if (!settings.Enabled)
            return settings;

        bool oidcEnabled = configuration.GetValue<bool>(
            $"{OidcAuthenticationOptions.SectionName}:Enabled");

        services.AddSingleton(settings);
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        if (settings.OtpSender == EmailAuthenticationOptions.SmtpSender)
        {
            // The mail server also takes saved-search alerts (ADR-0070) and owner notices (ADR-0094).
            services.AddEmailSender(configuration, environment);
            services.AddSingleton<IEmailChangeNotifier, SmtpEmailChangeNotifier>();
            services.AddSingleton<IAccountTransferNotifier, SmtpEmailChangeNotifier>();
        }
        else
        {
            services.AddSingleton<IOtpSender, DevelopmentLogOtpSender>();
            services.AddSingleton<IEmailChangeNotifier, LogEmailChangeNotifier>();
            services.AddSingleton<IAccountTransferNotifier, LogEmailChangeNotifier>();
        }
        services.AddScoped<RequestEmailVerificationUseCase>();
        services.AddScoped<VerifyEmailUseCase>();
        services.AddScoped<GetMyEmailUseCase>();
        services.AddScoped<SendEmailChangeCodeUseCase>();
        services.AddScoped<ChangeEmailUseCase>();
        services.AddScoped<RefreshSessionUseCase>();
        services.AddScoped<RevokeSessionUseCase>();
        services.AddScoped<RevokeAllSessionsUseCase>();

        AuthenticationBuilder authentication = services.AddAuthentication();

        authentication.AddJwtBearer(
            EmailScheme,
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
                            ? EmailScheme
                            : JwtBearerDefaults.AuthenticationScheme;
                });
        }

        string defaultScheme = oidcEnabled ? SelectorScheme : EmailScheme;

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
