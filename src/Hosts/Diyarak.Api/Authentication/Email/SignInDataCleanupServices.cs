using Diyarak.Platform.Identity.Application;

namespace Diyarak.Api.Authentication.Email;

/// <summary>Configuration section <c>SignInDataCleanup</c> (ADR-0097).</summary>
internal sealed class SignInDataCleanupOptions
{
    public const string SectionName = "SignInDataCleanup";

    /// <summary>On by default: the privacy page promises it. Safe on every API instance.</summary>
    public bool Enabled { get; init; } = true;

    public int IntervalMinutes { get; init; } = 60;

    public void Validate()
    {
        if (Enabled && IntervalMinutes is < 5 or > 1440)
            throw new InvalidOperationException($"{SectionName}:IntervalMinutes must be 5-1440.");
    }
}

/// <summary>
/// Deletes stale verification codes and ended sessions on an interval. The first run is one interval
/// after start, so instances started together by a deploy do not all run at once.
/// </summary>
internal sealed partial class SignInDataCleanupWorker(
    IServiceScopeFactory scopes,
    SignInDataCleanupOptions options,
    BackgroundWorkRuns runs,
    ILogger<SignInDataCleanupWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "SignInDataCleanup";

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
            SignInDataPurge purge = await scope.ServiceProvider
                .GetRequiredService<PurgeStaleSignInDataUseCase>()
                .ExecuteAsync(cancellationToken);

            if (purge.Challenges + purge.Sessions + purge.Transfers > 0)
                LogPurge(logger, purge.Challenges, purge.Sessions, purge.Transfers);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A database outage is retried on the next tick.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sign-in data cleanup: {Challenges} verification codes, {Sessions} ended sessions and {Transfers} unused account transfers deleted.")]
    private static partial void LogPurge(ILogger logger, int challenges, int sessions, int transfers);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sign-in data cleanup failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class SignInDataCleanupServiceCollectionExtensions
{
    internal static IServiceCollection AddSignInDataCleanup(this IServiceCollection services, IConfiguration configuration)
    {
        SignInDataCleanupOptions options =
            configuration.GetSection(SignInDataCleanupOptions.SectionName).Get<SignInDataCleanupOptions>() ?? new SignInDataCleanupOptions();
        options.Validate();
        services.AddSingleton(options);

        if (!options.Enabled)
            return services;

        services.AddSingleton<SignInDataCleanupWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<SignInDataCleanupWorker>());
        return services;
    }
}
