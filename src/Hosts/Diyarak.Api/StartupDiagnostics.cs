using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Diyarak.Api;

internal static partial class StartupDiagnostics
{
    internal static void LogStartupInfo(WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Diyarak.Api.Startup");

        string version = typeof(Program).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "unknown";

        int endpointCount = app.Services
            .GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>()
            .Endpoints.Count;

        LogApplicationStarting(
            logger,
            version,
            app.Environment.EnvironmentName,
            RuntimeInformation.FrameworkDescription,
            endpointCount);

        RegisterLifecycleHooks(app, logger);
    }

    private static void RegisterLifecycleHooks(WebApplication app, ILogger logger)
    {
        var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
        long startTimestamp = Stopwatch.GetTimestamp();

        lifetime.ApplicationStarted.Register(() =>
        {
            TimeSpan elapsed = Stopwatch.GetElapsedTime(startTimestamp);
            LogApplicationStarted(logger, elapsed.TotalMilliseconds);
        });

        lifetime.ApplicationStopping.Register(() =>
            LogApplicationStopping(logger));

        lifetime.ApplicationStopped.Register(() =>
        {
            TimeSpan uptime = Stopwatch.GetElapsedTime(startTimestamp);
            LogApplicationStopped(logger, uptime.TotalSeconds);
        });
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Diyarak.Api starting — Version={Version}, Environment={Environment}, Runtime={Runtime}, Endpoints={EndpointCount}")]
    private static partial void LogApplicationStarting(
        ILogger logger,
        string version,
        string environment,
        string runtime,
        int endpointCount);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Information,
        Message = "Diyarak.Api started in {StartupMs:F0}ms")]
    private static partial void LogApplicationStarted(
        ILogger logger,
        double startupMs);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Information,
        Message = "Diyarak.Api stopping — graceful shutdown initiated")]
    private static partial void LogApplicationStopping(ILogger logger);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Information,
        Message = "Diyarak.Api stopped — total uptime {UptimeSeconds:F1}s")]
    private static partial void LogApplicationStopped(
        ILogger logger,
        double uptimeSeconds);
}
