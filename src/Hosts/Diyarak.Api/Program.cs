using System.Reflection;
using System.Runtime.InteropServices;
using Diyarak.Api.Authentication;
using Diyarak.Api.Authentication.Phone;
using Diyarak.Api.Market;
using Diyarak.Api.Moderation;
using Diyarak.Api.Payments;
using Diyarak.Api.RateLimiting;
using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Api;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Photos;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Persistence.PostgreSql;
using Diyarak.Platform.Storage.FileSystem;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.FileProviders;
using System.IO.Compression;
using Asp.Versioning;

const string CorsPolicy = "frontend";
const string CorrelationHeader = "X-Correlation-ID";

var builder = WebApplication.CreateBuilder(args);

builder.Host.ConfigureHostOptions(options => options.ShutdownTimeout = TimeSpan.FromSeconds(30));
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var postgresConnectionString =
    builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException(
        "Connection string 'Postgres' is not configured.");

var allowedOrigins =
    builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>()
    ?? [];

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Diyarak API";
        document.Info.Version = "v1";
        document.Info.Description = "Syrian real estate platform API";
        return Task.CompletedTask;
    });
});

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);

builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("Public", policy =>
        policy.Expire(TimeSpan.FromSeconds(60)).SetVaryByQuery("*"));
});

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = ApiVersionReader.Combine(
        new HeaderApiVersionReader("api-version"),
        new QueryStringApiVersionReader("api-version"));
});

builder.Services.AddDiyarakAuthentication(
    builder.Configuration);

PhoneAuthenticationOptions phoneAuthentication =
    builder.Services.AddPhoneAuthentication(
        builder.Configuration,
        builder.Environment);

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] =
            context.HttpContext.TraceIdentifier;
    };
});

builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields =
        HttpLoggingFields.RequestPropertiesAndHeaders |
        HttpLoggingFields.ResponsePropertiesAndHeaders |
        HttpLoggingFields.Duration;

    options.RequestHeaders.Add(CorrelationHeader);
    options.ResponseHeaders.Add(CorrelationHeader);

    options.CombineLogs = true;
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        CorsPolicy,
        policy =>
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
});

builder.Services
   .AddHealthChecks()
   .AddCheck(
       "self",
       () => HealthCheckResult.Healthy(),
       tags: ["ready"])
   .AddDbContextCheck<PlatformDbContext>(
       name: "postgresql",
       failureStatus: HealthStatus.Unhealthy,
       tags: ["ready"]);

builder.Services.AddClientRateLimiting(
    builder.Configuration);

bool trustedProxiesConfigured =
    builder.Services.AddTrustedProxies(builder.Configuration);

builder.Services.AddRequestTimeouts(options =>
{
    options.DefaultPolicy = new RequestTimeoutPolicy
    {
        Timeout = TimeSpan.FromSeconds(30),
        TimeoutStatusCode =
            StatusCodes.Status504GatewayTimeout
    };
});

builder.Services.AddPostgreSqlPersistence(
    postgresConnectionString);

builder.Services.AddUseCasesFromAssemblies(
    typeof(CreatePropertyUseCase).Assembly,
    typeof(Diyarak.Platform.Identity.Application.RequestPhoneVerificationUseCase).Assembly);
builder.Services.AddModeration(builder.Configuration);
builder.Services.AddPayments();
// After phone authentication, which registers the SMS gateway the alerts reuse.
builder.Services.AddSavedSearchAlerts(builder.Configuration, builder.Environment);

builder.Services.TryAddSingleton<IClock>(SystemClock.Instance);
builder.Services.AddSingleton<IListingPhotoStorage>(
    _ => new FileSystemListingPhotoStorage(
        builder.Configuration["Media:FileSystem:RootPath"]
        ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "media")));

var app = builder.Build();

if (trustedProxiesConfigured)
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseResponseCompression();

app.UseHttpLogging();

app.Use(async (context, next) =>
{
    string correlationId;

    if (context.Request.Headers.TryGetValue(
            CorrelationHeader,
            out var suppliedCorrelationId) &&
        suppliedCorrelationId.Count == 1 &&
        !string.IsNullOrWhiteSpace(suppliedCorrelationId[0]) &&
        suppliedCorrelationId[0]!.Length <= 64)
    {
        correlationId = suppliedCorrelationId[0]!;
    }
    else
    {
        correlationId = context.TraceIdentifier;
    }

    context.TraceIdentifier = correlationId;

    context.Response.Headers[CorrelationHeader] =
        correlationId;

    await next(context);
});

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] =
        "nosniff";

    context.Response.Headers["X-Frame-Options"] =
        "DENY";

    context.Response.Headers["Referrer-Policy"] =
        "no-referrer";

    context.Response.Headers["Permissions-Policy"] =
        "camera=(), microphone=(), geolocation=()";

    bool isDevelopmentFrontend =
        app.Environment.IsDevelopment() &&
        context.Request.Path.StartsWithSegments("/app");

    if (isDevelopmentFrontend)
    {
        context.Response.OnStarting(
            () =>
            {
                context.Response.Headers["Cache-Control"] =
                    "no-store";

                return Task.CompletedTask;
            });
    }

    context.Response.Headers["Content-Security-Policy"] =
        isDevelopmentFrontend
            ? "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; base-uri 'self'; form-action 'none'; frame-ancestors 'none'"
            : "default-src 'none'; frame-ancestors 'none'";

    await next(context);
});

app.UseMiddleware<RequestLoggingMiddleware>();

app.UseRouting();

app.Use(async (context, next) =>
{
    if (context.GetEndpoint()?.Metadata
            .GetMetadata<MarketManagementEndpointMetadata>() is not null)
    {
        context.Response.OnStarting(
            static state =>
            {
                var response = (HttpResponse)state;
                response.Headers["Cache-Control"] = "no-store";
                return Task.CompletedTask;
            },
            context.Response);
    }

    await next(context);
});

app.UseCors(CorsPolicy);

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<LogEnrichmentMiddleware>();

app.UseOutputCache();
app.UseRequestTimeouts();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    var frontendPath = Path.GetFullPath(
        Path.Combine(
            app.Environment.ContentRootPath,
            "..",
            "..",
            "Frontend",
            "Diyarak.Web"));

    if (Directory.Exists(frontendPath))
    {
        app.UseDefaultFiles(
            new DefaultFilesOptions
            {
                FileProvider = new PhysicalFileProvider(frontendPath),
                RequestPath = "/app"
            });

        app.UseStaticFiles(
            new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(frontendPath),
                RequestPath = "/app"
            });
    }
}

app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions
    {
        Predicate = _ => false
    });

app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions
    {
        Predicate = check =>
            check.Tags.Contains("ready")
    });

app.MapHealthChecks("/health");

app.MapGet(
        "/",
        () =>
            Results.Ok(new
            {
                service = "Diyarak.Api",
                status = "Running",
            }));

app.MapGet(
        "/api/version",
        (IHostEnvironment env) =>
            Results.Ok(new
            {
                version = typeof(Program).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                    ?.InformationalVersion ?? "unknown",
                environment = env.EnvironmentName,
                dotnetVersion = RuntimeInformation.FrameworkDescription,
            }))
    .WithTags("System")
    .WithSummary("Get application version and build info")
    .CacheOutput("Public");

app.MapPublicMarketListingEndpoints();
app.MapPublicMarketListingPhotoEndpoints();
app.MapPublicListingContactEndpoints();
app.MapPublicListingViewEndpoints();
app.MapPublicAgencyEndpoints();
app.MapPublicListingReportEndpoints();

if (phoneAuthentication.Enabled)
{
    app.MapPhoneAuthenticationEndpoints();
}

if (phoneAuthentication.Enabled ||
    builder.Configuration.GetValue<bool>(
        $"{OidcAuthenticationOptions.SectionName}:Enabled"))
{
    app.MapMarketPropertyEndpoints();
    app.MapMarketListingEndpoints();
    app.MapMarketListingPhotoManagementEndpoints();
    app.MapMarketFavoriteEndpoints();
    app.MapMarketSavedSearchEndpoints();
    app.MapMarketListingStatisticsEndpoints();
    app.MapMarketAgencyEndpoints();
    app.MapMarketBulkImportEndpoints();
    app.MapMarketOffPlanProjectEndpoints();
    app.MapMarketPriceReportEndpoints();
    app.MapMarketContractorEndpoints();
    app.MapMarketReviewEndpoints();
    app.MapPaymentEndpoints();
    app.MapModerationEndpoints();
}

app.Run();

public partial class Program { }
