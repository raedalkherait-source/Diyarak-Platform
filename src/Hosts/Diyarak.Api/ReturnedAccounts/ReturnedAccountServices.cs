using Diyarak.Market.Application.Accounts;

namespace Diyarak.Api.ReturnedAccounts;

/// <summary>
/// Deletes accounts again that a restored backup brought back (ADR-0164). Runs right after the start, since
/// the API is stopped for a restore, and every hour for a list that arrives later. Safe on every
/// instance, and not configurable: the privacy page promises that a deleted account is gone.
/// </summary>
internal sealed partial class ReturnedAccountWorker(
    IServiceScopeFactory scopes,
    BackgroundWorkRuns runs,
    ILogger<ReturnedAccountWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "ReturnedAccounts";

    private const int MaximumAccountsPerRun = 1000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));

        do
            await RunOnceAsync(stoppingToken);
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            RepeatedErasures run = await scope.ServiceProvider
                .GetRequiredService<RepeatErasuresUseCase>()
                .ExecuteAsync(MaximumAccountsPerRun, cancellationToken);

            if (run.Erased + run.Failed > 0)
                LogRun(logger, run.Erased, run.Failed);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A database outage is retried on the next tick.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Accounts that came back with a restored backup: {Erased} deleted again, {Failed} left for the next run.")]
    private static partial void LogRun(ILogger logger, int erased, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Deleting returned accounts again failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class ReturnedAccountServiceCollectionExtensions
{
    internal static IServiceCollection AddReturnedAccountErasure(this IServiceCollection services)
    {
        services.AddSingleton<ReturnedAccountWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<ReturnedAccountWorker>());
        return services;
    }
}
