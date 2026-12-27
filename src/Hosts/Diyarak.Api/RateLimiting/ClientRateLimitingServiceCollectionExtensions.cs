using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Diyarak.Api.RateLimiting;

/// <summary>
/// Requests allowed in a window: to everybody behind one address together, and to one signed-in user
/// wherever they are (ADR-0124).
/// </summary>
internal sealed record ClientLimit(int PerAddress, int PerUser, int WindowSeconds)
{
    /// <summary>
    /// Reads <c>PermitLimit</c> (per address), <c>UserPermitLimit</c> and <c>WindowSeconds</c>, and
    /// uses these values for what is not set.
    /// </summary>
    internal ClientLimit Read(IConfigurationSection section)
    {
        return new ClientLimit(
            Positive("PermitLimit", PerAddress),
            Positive("UserPermitLimit", PerUser),
            Positive("WindowSeconds", WindowSeconds));

        int Positive(string key, int fallback)
        {
            int value = section.GetValue<int?>(key) ?? fallback;
            return value > 0
                ? value
                : throw new InvalidOperationException($"'{section.Path}:{key}' must be positive.");
        }
    }

    internal RateLimitPartition<string> For(HttpContext httpContext)
    {
        string? user = RateLimitClient.UserKey(httpContext);
        int permits = user is null ? PerAddress : PerUser;

        return RateLimitPartition.GetFixedWindowLimiter(
            user ?? RateLimitClient.AddressKey(httpContext.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromSeconds(WindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
    }
}

internal static class ClientRateLimitingServiceCollectionExtensions
{
    internal const string SectionName = "RateLimiting";

    /// <summary>Asking for a sign-in code. What codes may cost is limited apart (ADR-0123).</summary>
    internal const string OtpPolicy = "otp";

    /// <summary>Entering a sign-in code. Each code allows five attempts, whatever this limit says.</summary>
    internal const string OtpVerifyPolicy = "otp-verify";

    /// <summary>Revealing publisher phone numbers, limiting scraping.</summary>
    internal const string ContactPolicy = "contact";

    /// <summary>Anonymous listing reports.</summary>
    internal const string ReportPolicy = "report";

    /// <summary>Messages from the contact page.</summary>
    internal const string MessagePolicy = "message";

    /// <summary>Listing view beacons, bounding how far one client can inflate counts.</summary>
    internal const string ViewPolicy = "view";

    /// <summary>
    /// Photo content. It takes the place of the global limit: a page shows dozens of photos, and
    /// they would use up what the visitor needs for pages and sign-in.
    /// </summary>
    internal const string PhotoPolicy = "photo";

    internal static readonly ClientLimit DefaultLimit = new(PerAddress: 1000, PerUser: 300, WindowSeconds: 60);

    /// <summary>The policies' configuration sections and default limits.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Section, ClientLimit Default)> Policies =
        new Dictionary<string, (string, ClientLimit)>(StringComparer.Ordinal)
        {
            [OtpPolicy] = ("Otp", new(PerAddress: 30, PerUser: 30, WindowSeconds: 900)),
            [OtpVerifyPolicy] = ("OtpVerify", new(PerAddress: 90, PerUser: 90, WindowSeconds: 900)),
            [ContactPolicy] = ("Contact", new(PerAddress: 150, PerUser: 30, WindowSeconds: 900)),
            [ReportPolicy] = ("Report", new(PerAddress: 10, PerUser: 10, WindowSeconds: 3600)),
            [MessagePolicy] = ("Message", new(PerAddress: 20, PerUser: 10, WindowSeconds: 3600)),
            [ViewPolicy] = ("View", new(PerAddress: 600, PerUser: 120, WindowSeconds: 3600)),
            [PhotoPolicy] = ("Photo", new(PerAddress: 3000, PerUser: 600, WindowSeconds: 60)),
        };

    /// <summary>
    /// Registers a global fixed-window limiter partitioned per client so that a single client
    /// cannot exhaust capacity for everyone else. Health probes are exempt, and photos have a
    /// limit of their own.
    /// </summary>
    /// <remarks>
    /// When the API runs behind a reverse proxy, forwarded headers must be configured for
    /// trusted proxies only; otherwise every request is attributed to the proxy address. The
    /// limiter must run after authentication, which tells signed-in users apart.
    /// </remarks>
    internal static IServiceCollection AddClientRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        IConfigurationSection section = configuration.GetSection(SectionName);
        ClientLimit global = DefaultLimit.Read(section);
        // Read here, so that a wrong setting stops the start.
        (string Policy, ClientLimit Limit)[] policies =
            [.. Policies.Select(policy => (policy.Key, policy.Value.Default.Read(section.GetSection(policy.Value.Section))))];

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode =
                StatusCodes.Status429TooManyRequests;

            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(
                        MetadataName.RetryAfter,
                        out TimeSpan retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds))
                        .ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };

            foreach ((string policy, ClientLimit limit) in policies)
                options.AddPolicy(policy, limit.For);

            options.GlobalLimiter =
                PartitionedRateLimiter.Create<HttpContext, string>(
                    httpContext =>
                    {
                        if (httpContext.Request.Path.StartsWithSegments("/health"))
                        {
                            return RateLimitPartition.GetNoLimiter("health");
                        }

                        if (httpContext.GetEndpoint()?.Metadata
                                .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == PhotoPolicy)
                        {
                            return RateLimitPartition.GetNoLimiter(PhotoPolicy);
                        }

                        return global.For(httpContext);
                    });
        });

        return services;
    }
}
