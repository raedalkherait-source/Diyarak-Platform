using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api;

/// <summary>Records when the monitor outside the server last asked, so that the review panel tells when it has stopped (ADR-0305).</summary>
internal sealed partial class SiteMonitorVisits(IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<SiteMonitorVisits> logger)
{
    /// <summary>What <c>deploy/monitor/check-site.sh</c> says it is.</summary>
    internal const string Agent = "diyarak-site-monitor";

    /// <summary>The monitor asks every quarter of an hour. Anybody may ask as often as they like, so the database is written only now and then.</summary>
    internal static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

    private long _nextTicks;

    public async Task RecordAsync(HttpContext context)
    {
        if (!context.Request.Headers.UserAgent.ToString().StartsWith(Agent, StringComparison.Ordinal))
            return;

        DateTimeOffset now = timeProvider.GetUtcNow();
        long next = Interlocked.Read(ref _nextTicks);
        if (now.UtcTicks < next || Interlocked.CompareExchange(ref _nextTicks, (now + Every).UtcTicks, next) != next)
            return;

        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            // The answer has gone out, and the monitor may hang up before this is written.
            await scope.ServiceProvider.GetRequiredService<RecordSiteMonitorVisitUseCase>().ExecuteAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotRecorded(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The visit of the site monitor could not be recorded.")]
    private static partial void LogNotRecorded(ILogger logger, Exception exception);
}
