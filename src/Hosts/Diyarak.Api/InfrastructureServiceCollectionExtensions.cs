using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Diyarak.Platform.Persistence.PostgreSql;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Diyarak.Api;

internal static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddJsonDefaults(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
            options.SerializerOptions.Converters.Add(new StorableStringConverter());
            options.SerializerOptions.Converters.Add(new StorableElementConverter());
        });
        return services;
    }

    public static IServiceCollection AddRequestDecompressionDefaults(this IServiceCollection services)
    {
        services.AddRequestDecompression();
        return services;
    }

    public static IServiceCollection AddResponseCompressionDefaults(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<BrotliCompressionProviderOptions>(options =>
            options.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(options =>
            options.Level = CompressionLevel.Fastest);
        return services;
    }

    public static IServiceCollection AddApiVersioningDefaults(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
            options.ApiVersionReader = ApiVersionReader.Combine(
                new HeaderApiVersionReader("api-version"),
                new QueryStringApiVersionReader("api-version"));
        });
        return services;
    }

    public static IServiceCollection AddHttpLoggingDefaults(this IServiceCollection services)
    {
        services.AddHttpLogging(options =>
        {
            options.LoggingFields =
                HttpLoggingFields.RequestPropertiesAndHeaders |
                HttpLoggingFields.ResponsePropertiesAndHeaders |
                HttpLoggingFields.Duration;

            options.RequestHeaders.Add("X-Correlation-ID");
            options.ResponseHeaders.Add("X-Correlation-ID");
            options.CombineLogs = true;
        });
        return services;
    }

    public static IServiceCollection AddHealthCheckDefaults(this IServiceCollection services)
    {
        services.AddSingleton<SignInCodesHealthCheck>();
        services.AddSingleton<SiteMonitorVisits>();
        services
            .AddHealthChecks()
            .AddCheck<SignInCodesHealthCheck>("signInCodes", tags: [SignInCodesHealthCheck.Tag])
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["ready"])
            .AddDbContextCheck<PlatformDbContext>(
                name: "postgresql",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"]);
        return services;
    }

    public static IServiceCollection AddRequestTimeoutDefaults(this IServiceCollection services)
    {
        services.AddRequestTimeouts(options =>
        {
            options.DefaultPolicy = new RequestTimeoutPolicy
            {
                Timeout = TimeSpan.FromSeconds(30),
                TimeoutStatusCode = StatusCodes.Status504GatewayTimeout
            };
            options.AddPolicy("Upload", new RequestTimeoutPolicy
            {
                Timeout = TimeSpan.FromSeconds(60),
                TimeoutStatusCode = StatusCodes.Status504GatewayTimeout
            });
        });
        return services;
    }
}
