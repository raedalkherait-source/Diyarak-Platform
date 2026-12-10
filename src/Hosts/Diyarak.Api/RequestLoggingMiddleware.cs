using System.Diagnostics;

namespace Diyarak.Api;

internal sealed partial class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        long start = Stopwatch.GetTimestamp();

        try
        {
            await next(context);
        }
        finally
        {
            long elapsedMs = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;

            int statusCode = context.Response.StatusCode;
            string method = context.Request.Method;
            string path = context.Request.Path.Value ?? "/";

            if (statusCode >= 500)
                Log.RequestServerError(logger, method, path, statusCode, elapsedMs);
            else if (statusCode >= 400)
                Log.RequestClientError(logger, method, path, statusCode, elapsedMs);
            else
                Log.RequestCompleted(logger, method, path, statusCode, elapsedMs);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "{Method} {Path} responded {StatusCode} in {ElapsedMs}ms")]
        public static partial void RequestCompleted(ILogger logger, string method, string path, int statusCode, long elapsedMs);

        [LoggerMessage(Level = LogLevel.Warning, Message = "{Method} {Path} responded {StatusCode} in {ElapsedMs}ms")]
        public static partial void RequestClientError(ILogger logger, string method, string path, int statusCode, long elapsedMs);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Method} {Path} responded {StatusCode} in {ElapsedMs}ms")]
        public static partial void RequestServerError(ILogger logger, string method, string path, int statusCode, long elapsedMs);
    }
}
