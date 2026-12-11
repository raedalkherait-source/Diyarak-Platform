namespace Diyarak.Api;

internal sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        bool isDevelopmentFrontend =
            environment.IsDevelopment() &&
            context.Request.Path.StartsWithSegments("/app");

        if (isDevelopmentFrontend)
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["Cache-Control"] = "no-store";
                return Task.CompletedTask;
            });
        }

        context.Response.Headers["Content-Security-Policy"] =
            isDevelopmentFrontend
                ? "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; base-uri 'self'; form-action 'none'; frame-ancestors 'none'"
                : "default-src 'none'; frame-ancestors 'none'";

        await next(context);
    }
}
