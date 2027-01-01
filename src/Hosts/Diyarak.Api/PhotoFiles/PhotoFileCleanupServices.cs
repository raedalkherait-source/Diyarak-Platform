using Diyarak.Market.Application.Photos;

namespace Diyarak.Api.PhotoFiles;

/// <summary>Configuration section <c>PhotoFileCleanup</c> (ADR-0116).</summary>
internal sealed class PhotoFileCleanupOptions
{
    public const string SectionName = "PhotoFileCleanup";

    /// <summary>On by default: the privacy page promises that deleted photos go. Safe on every API instance.</summary>
    public bool Enabled { get; init; } = true;

    public int IntervalMinutes { get; init; } = 60;

    public void Validate()
    {
        if (Enabled && IntervalMinutes is < 5 or > 1440)
            throw new InvalidOperationException($"{SectionName}:IntervalMinutes must be 5-1440.");
    }
}

/// <summary>
/// Tries again to delete photo files the storage refused to delete, and files of uploads that stopped
/// half-way. The first run is one interval after start.
/// </summary>
internal sealed partial class PhotoFileCleanupWorker(
    IServiceScopeFactory scopes,
    PhotoFileCleanupOptions options,
    BackgroundWorkRuns runs,
    ILogger<PhotoFileCleanupWorker> logger) : BackgroundService
{
    /// <summary>Its name in the review panel (ADR-0306).</summary>
    internal const string Work = "PhotoFileCleanup";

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
            PhotoFileRetry run = await scope.ServiceProvider
                .GetRequiredService<RetryPhotoFileDeletionsUseCase>()
                .ExecuteAsync(cancellationToken);

            if (run.Failed > 0)
                LogRefused(logger, run.Failed, run.Deleted);
            else if (run.Deleted > 0)
                LogDeleted(logger, run.Deleted);
            runs.Succeeded(Work);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A database outage is retried on the next tick.
            LogFailure(logger, exception);
            runs.Failed(Work);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Photo file cleanup: {Deleted} files deleted.")]
    private static partial void LogDeleted(ILogger logger, int deleted);

    [LoggerMessage(Level = LogLevel.Error, Message = "Photo file cleanup: {Failed} files could not be deleted and stay queued, {Deleted} deleted. Check the photo storage.")]
    private static partial void LogRefused(ILogger logger, int failed, int deleted);

    [LoggerMessage(Level = LogLevel.Error, Message = "Photo file cleanup failed.")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}

internal static class PhotoFileCleanupServiceCollectionExtensions
{
    internal static IServiceCollection AddPhotoFileCleanup(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<PhotoFileRemover>();

        PhotoFileCleanupOptions options =
            configuration.GetSection(PhotoFileCleanupOptions.SectionName).Get<PhotoFileCleanupOptions>() ?? new PhotoFileCleanupOptions();
        options.Validate();
        services.AddSingleton(options);

        if (!options.Enabled)
            return services;

        services.AddSingleton<PhotoFileCleanupWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<PhotoFileCleanupWorker>());
        return services;
    }
}
