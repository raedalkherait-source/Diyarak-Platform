using Diyarak.Api.OwnerNotices;

namespace Diyarak.Api.ListingExpiry;

/// <summary>Configuration section <c>ListingExpiry</c> (ADR-0110).</summary>
internal sealed class ListingExpiryOptions
{
    public const string SectionName = "ListingExpiry";

    /// <summary>Off by default: it pauses publishers' listings, so the operator chooses when to start.</summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// How long a Published listing stays shown without its publisher confirming it. The publisher is
    /// asked to confirm it a week before, and it is never paused sooner than a week after that.
    /// </summary>
    public int AfterDays { get; init; } = 60;

    public int IntervalMinutes { get; init; } = 60;

    public int MaximumListingsPerRun { get; init; } = 100;

    /// <summary>
    /// The time to confirm a Published listing by, so it is not paused
    /// (<see cref="ListingExpiryRules.ConfirmBy"/>). <c>null</c> when expiry is off.
    /// </summary>
    public DateTimeOffset? ConfirmBy(
        DateTimeOffset? confirmedAt,
        DateTimeOffset? featuredUntil,
        DateTimeOffset? requestedAt,
        DateTimeOffset now)
    {
        if (!Enabled || confirmedAt is not { } at)
            return null;

        return ListingExpiryRules.ConfirmBy(TimeSpan.FromDays(AfterDays), at, featuredUntil, requestedAt, now);
    }

    /// <param name="ownerNoticesEnabled">
    /// Whether owner notices are sent (ADR-0094). Expiry needs them, so publishers are asked by email
    /// before their listings are paused.
    /// </param>
    public void Validate(bool ownerNoticesEnabled)
    {
        if (!Enabled)
            return;

        if (!ownerNoticesEnabled)
            throw new InvalidOperationException(
                $"{SectionName} needs {OwnerNoticeOptions.SectionName}:Enabled, so publishers are asked by email before their listings are paused.");

        if (AfterDays is < 14 or > 365)
            throw new InvalidOperationException($"{SectionName}:AfterDays must be 14-365.");

        if (IntervalMinutes is < 5 or > 1440)
            throw new InvalidOperationException($"{SectionName}:IntervalMinutes must be 5-1440.");

        if (MaximumListingsPerRun is < 1 or > 1000)
            throw new InvalidOperationException($"{SectionName}:MaximumListingsPerRun must be 1-1000.");
    }
}

/// <summary>
/// Asks publishers to confirm their listings, and pauses the ones nobody confirmed, on an interval,
/// leaving a notice for each publisher (ADR-0110). The first run is one interval after start, so
/// instances started together by a deploy do not all run at once. Instances running together change
/// each listing once, because each change checks its version.
/// </summary>
internal sealed partial class ListingExpiryWorker(
    IServiceScopeFactory scopes,
    ListingExpiryOptions options,
    BackgroundWorkRuns runs,
    ILogger<ListingExpiryWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "ListingExpiry";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.IntervalMinutes));

        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunOnceAsync(stoppingToken);
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            ListingExpiryRun run = await scope.ServiceProvider
                .GetRequiredService<ExpireStaleListingsUseCase>()
                .ExecuteAsync(TimeSpan.FromDays(options.AfterDays), options.MaximumListingsPerRun, cancellationToken);

            if (run.Requested + run.Expired + run.Skipped > 0)
                LogRun(logger, run.Requested, run.Expired, run.Skipped);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A database outage is retried on the next tick.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listing expiry: {Requested} publishers asked to confirm, {Expired} stale listings paused, {Skipped} changed since they were found.")]
    private static partial void LogRun(ILogger logger, int requested, int expired, int skipped);

    [LoggerMessage(Level = LogLevel.Error, Message = "Listing expiry run failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class ListingExpiryServiceCollectionExtensions
{
    internal static IServiceCollection AddListingExpiry(this IServiceCollection services, IConfiguration configuration)
    {
        ListingExpiryOptions options =
            configuration.GetSection(ListingExpiryOptions.SectionName).Get<ListingExpiryOptions>() ?? new ListingExpiryOptions();
        options.Validate(configuration.GetValue<bool>($"{OwnerNoticeOptions.SectionName}:{nameof(OwnerNoticeOptions.Enabled)}"));
        services.AddSingleton(options);

        if (!options.Enabled)
            return services;

        services.AddSingleton<ListingExpiryWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<ListingExpiryWorker>());
        return services;
    }
}
