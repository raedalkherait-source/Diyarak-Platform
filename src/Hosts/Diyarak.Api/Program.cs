using System.Reflection;
using System.Runtime.InteropServices;
using Diyarak.Api;
using Diyarak.Api.Authentication.Email;
using Diyarak.Api.ListingExpiry;
using Diyarak.Api.Market;
using Diyarak.Api.Messaging;
using Diyarak.Api.Moderation;
using Diyarak.Api.ModeratorReminders;
using Diyarak.Api.OwnerNotices;
using Diyarak.Api.Payments;
using Diyarak.Api.PhotoFiles;
using Diyarak.Api.RateLimiting;
using Diyarak.Api.ReturnedAccounts;
using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Persistence.PostgreSql;
using Diyarak.Platform.Storage.FileSystem;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;

const string CorsPolicy = "frontend";

var builder = WebApplication.CreateBuilder(args);

// deploy/test-email.sh: sends one message, says what the provider answered, and ends (ADR-0266).
if (args is [EmailTrial.Command, ..])
{
    Environment.ExitCode = await EmailTrial.RunAsync(args.ElementAtOrDefault(1), builder.Configuration, Console.Out);
    return;
}

builder.Host.ConfigureHostOptions(options => options.ShutdownTimeout = TimeSpan.FromSeconds(30));
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 5 * 1024 * 1024;
    options.Limits.MaxRequestHeaderCount = 50;
    options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30);
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(2);
    options.Limits.MinRequestBodyDataRate = new Microsoft.AspNetCore.Server.Kestrel.Core.MinDataRate(
        bytesPerSecond: 240, gracePeriod: TimeSpan.FromSeconds(5));
});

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
    options.AddOperationTransformer((operation, context, _) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        bool requiresAuth = metadata.OfType<Microsoft.AspNetCore.Authorization.IAuthorizeData>().Any();

        if (requiresAuth)
        {
            operation.Responses?.TryAdd("401", new Microsoft.OpenApi.OpenApiResponse { Description = "Unauthorized" });
            operation.Responses?.TryAdd("403", new Microsoft.OpenApi.OpenApiResponse { Description = "Forbidden" });
        }

        string method = context.Description.HttpMethod ?? "GET";
        if (method is "POST" or "PUT" or "PATCH")
        {
            operation.Responses?.TryAdd("400", new Microsoft.OpenApi.OpenApiResponse { Description = "Bad request" });
            operation.Responses?.TryAdd("422", new Microsoft.OpenApi.OpenApiResponse { Description = "Validation error" });
        }

        operation.Responses?.TryAdd("429", new Microsoft.OpenApi.OpenApiResponse { Description = "Rate limit exceeded" });
        operation.Responses?.TryAdd("500", new Microsoft.OpenApi.OpenApiResponse { Description = "Server error" });

        return Task.CompletedTask;
    });
});

builder.Services.AddJsonDefaults();
builder.Services.AddRequestDecompressionDefaults();
builder.Services.AddResponseCompressionDefaults();
// Listings, agencies, contractors and projects are not cached: an answer from before one was sold,
// hidden or deleted would outlive it (ADR-0111).
builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("Public", policy =>
        policy.Expire(TimeSpan.FromSeconds(60)).SetVaryByQuery("*"));
    // Tagged so a new, deleted or moderated review shows at once instead of after a minute.
    options.AddPolicy(MarketReviewEndpointRouteBuilderExtensions.CachePolicy, policy =>
        policy.Expire(TimeSpan.FromSeconds(60)).SetVaryByQuery("*").Tag(MarketReviewEndpointRouteBuilderExtensions.CacheTag));
    // The reports take no query parameters, so an added query string must not skip the cache and
    // make the API read every priced listing again (ADR-0095).
    options.AddPolicy(MarketPriceReportEndpointRouteBuilderExtensions.CachePolicy, policy =>
        policy.Expire(TimeSpan.FromSeconds(60)).SetVaryByQuery(queryKeys: []));
});
builder.Services.AddApiVersioningDefaults();

builder.Services.AddDiyarakAuthentication(
    builder.Configuration);

EmailAuthenticationOptions emailAuthentication =
    builder.Services.AddEmailAuthentication(
        builder.Configuration,
        builder.Environment);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] =
            context.HttpContext.TraceIdentifier;
    };
});

builder.Services.AddHttpLoggingDefaults();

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

builder.Services.AddHealthCheckDefaults();

builder.Services.AddClientRateLimiting(
    builder.Configuration);

bool trustedProxiesConfigured =
    builder.Services.AddTrustedProxies(builder.Configuration);

builder.Services.AddRequestTimeoutDefaults();

builder.Services.AddPostgreSqlPersistence(
    postgresConnectionString);

builder.Services.AddUseCasesFromAssemblies(
    typeof(CreatePropertyUseCase).Assembly,
    typeof(Diyarak.Platform.Identity.Application.RequestEmailVerificationUseCase).Assembly);
builder.Services.AddScoped<Diyarak.Market.Application.Statistics.NumberRequestCounter>();
builder.Services.AddModeration(builder.Configuration);
builder.Services.AddPayments();
// What the workers below report, for the review panel (ADR-0306).
builder.Services.AddSingleton<BackgroundWorkRuns>();
builder.Services.AddSingleton<IBackgroundWorkState>(provider => provider.GetRequiredService<BackgroundWorkRuns>());
// After email authentication, which registers the email gateway the alerts reuse.
builder.Services.AddSavedSearchAlerts(builder.Configuration, builder.Environment);
builder.Services.AddOwnerNotices(builder.Configuration, builder.Environment);
builder.Services.AddModeratorReminders(builder.Configuration, builder.Environment);
builder.Services.AddSignInDataCleanup(builder.Configuration);
builder.Services.AddListingExpiry(builder.Configuration);
builder.Services.AddPhotoFileCleanup(builder.Configuration);
builder.Services.AddReturnedAccountErasure();

builder.Services.TryAddSingleton<TimeProvider>(TimeProvider.System);
string mediaRoot = builder.Configuration["Media:FileSystem:RootPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "media");
builder.Services.AddSingleton<IListingPhotoStorage>(_ => new FileSystemListingPhotoStorage(mediaRoot));
// The hourly limit for new addresses, seen over a whole day (ADR-0123), and as it holds in this hour (ADR-0299).
builder.Services.AddSingleton(provider => new SystemStatusLimits(
    emailAuthentication.UnusedNewAddressCodesPerHour,
    provider.GetRequiredService<SignInCodeBudget>().UnusedNewAddressCodesPerHour));
builder.Services.AddSingleton<IStorageSpaceReader>(_ => new FileSystemStorageSpaceReader(mediaRoot));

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
app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    if (response.HasStarted || response.ContentLength > 0)
        return;

    var statusCode = response.StatusCode;
    var problem = new Microsoft.AspNetCore.Http.HttpValidationProblemDetails
    {
        Status = statusCode,
        Title = Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(statusCode),
        Detail = statusCode switch
        {
            StatusCodes.Status404NotFound => "The requested resource was not found.",
            StatusCodes.Status405MethodNotAllowed => "The HTTP method is not allowed for this resource.",
            StatusCodes.Status406NotAcceptable => "The requested media type is not supported.",
            StatusCodes.Status408RequestTimeout => "The request timed out.",
            StatusCodes.Status415UnsupportedMediaType => "The request content type is not supported.",
            StatusCodes.Status429TooManyRequests => "Too many requests. Please try again later.",
            _ => null,
        },
    };
    problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

    await response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", context.HttpContext.RequestAborted);
});
app.UseRequestDecompression();
app.UseResponseCompression();

app.UseHttpLogging();
app.UseMiddleware<TracingMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

app.UseRouting();

// A NUL character in a query value, which PostgreSQL refuses (ADR-0160).
app.Use((context, next) =>
{
    if (context.Request.QueryString.Value?.Contains("%00", StringComparison.Ordinal) != true)
        return next(context);

    context.Response.StatusCode = StatusCodes.Status400BadRequest;
    return Task.CompletedTask;
});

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
        Predicate = _ => false,
        ResponseWriter = HealthCheckResponseWriter.WriteAsync,
    });

app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions
    {
        Predicate = check =>
            check.Tags.Contains("ready"),
        ResponseWriter = HealthCheckResponseWriter.WriteAsync,
    });

// Apart from the others: the server itself works, and restarting it would not help. The monitor outside the server asks here, and
// its visits are recorded for the review panel (ADR-0305).
app.MapHealthChecks(
    "/health/sign-in",
    new HealthCheckOptions
    {
        Predicate = check =>
            check.Tags.Contains(SignInCodesHealthCheck.Tag),
        ResponseWriter = async (context, report) =>
        {
            await HealthCheckResponseWriter.WriteAsync(context, report);
            await context.RequestServices.GetRequiredService<SiteMonitorVisits>().RecordAsync(context);
        },
    });

app.MapHealthChecks(
    "/health",
    new HealthCheckOptions
    {
        Predicate = check =>
            !check.Tags.Contains(SignInCodesHealthCheck.Tag),
        ResponseWriter = HealthCheckResponseWriter.WriteAsync,
    });

app.MapGet(
        "/",
        () =>
            Results.Ok(new
            {
                service = "Diyarak.Api",
                status = "Running",
            }))
    .WithName("GetRoot");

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
    .CacheOutput("Public")
    .WithName("GetVersion");

app.MapPublicMarketListingEndpoints();
app.MapPublicMarketListingPhotoEndpoints();
app.MapPublicListingContactEndpoints();
app.MapPublicListingViewEndpoints();
app.MapPublicAgencyEndpoints();
app.MapPublicReportEndpoints();

if (emailAuthentication.Enabled)
{
    app.MapEmailAuthenticationEndpoints();
}

if (emailAuthentication.Enabled ||
    builder.Configuration.GetValue<bool>(
        $"{OidcAuthenticationOptions.SectionName}:Enabled"))
{
    app.MapMarketPropertyEndpoints();
    app.MapMarketListingEndpoints();
    app.MapContactPhoneEndpoints();
    app.MapReviewEmailEndpoints();
    app.MapMarketListingPhotoManagementEndpoints();
    app.MapMarketFavoriteEndpoints();
    app.MapMarketAccountEndpoints();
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

StartupDiagnostics.LogStartupInfo(app);

app.Run();

public partial class Program { }
