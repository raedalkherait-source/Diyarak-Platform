using Microsoft.AspNetCore.Diagnostics;

namespace Diyarak.Api;

internal sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // The sender's mistake, such as a broken body. Production answers it before it gets here, but
        // Development throws it (ADR-0160).
        if (exception is BadHttpRequestException refused)
        {
            await Results.Problem(statusCode: refused.StatusCode).ExecuteAsync(httpContext);
            return true;
        }

        LogUnhandledException(logger, exception, httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await Results.Problem(
            title: "An unexpected error occurred",
            statusCode: StatusCodes.Status500InternalServerError,
            type: "https://tools.ietf.org/html/rfc9110#section-15.6.1")
            .ExecuteAsync(httpContext);

        return true;
    }

    [LoggerMessage(LogLevel.Error, "Unhandled exception during {Method} {Path}")]
    private static partial void LogUnhandledException(
        ILogger logger, Exception exception, string method, string path);
}
