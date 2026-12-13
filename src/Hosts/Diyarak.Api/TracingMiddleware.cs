using System.Diagnostics;

namespace Diyarak.Api;

internal sealed class TracingMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        string operationName = endpoint?.DisplayName ?? context.Request.Path;

        using Activity? activity = Diagnostics.ActivitySource.StartActivity(
            operationName,
            ActivityKind.Server);

        if (activity is not null)
        {
            activity.SetTag("http.method", context.Request.Method);
            activity.SetTag("http.url", context.Request.Path.Value);
            activity.SetTag("http.route", endpoint?.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.RouteNameMetadata>()?.RouteName);

            var tags = endpoint?.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Http.Metadata.ITagsMetadata>();
            if (tags is { Count: > 0 })
            {
                activity.SetTag("api.tags", string.Join(",", tags.SelectMany(t => t.Tags)));
            }
        }

        await next(context);

        if (activity is not null)
        {
            activity.SetTag("http.status_code", context.Response.StatusCode);

            if (context.Response.StatusCode >= 400)
            {
                activity.SetStatus(ActivityStatusCode.Error);
            }
        }
    }
}
