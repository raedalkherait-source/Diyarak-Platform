using System.Security.Claims;

namespace Diyarak.Api;

internal sealed class LogEnrichmentMiddleware(RequestDelegate next, ILogger<LogEnrichmentMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["RequestId"] = context.TraceIdentifier,
            ["RequestPath"] = context.Request.Path.Value,
            ["UserId"] = context.User.FindFirstValue("sub"),
        });

        await next(context);
    }
}
