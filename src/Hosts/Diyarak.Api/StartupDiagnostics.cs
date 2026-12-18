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
}
