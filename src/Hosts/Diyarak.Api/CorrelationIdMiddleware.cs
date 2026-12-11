namespace Diyarak.Api;

internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    private const string Header = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context)
    {
        string correlationId;

        if (context.Request.Headers.TryGetValue(Header, out var supplied) &&
            supplied.Count == 1 &&
            !string.IsNullOrWhiteSpace(supplied[0]) &&
            supplied[0]!.Length <= 64)
        {
            correlationId = supplied[0]!;
        }
        else
        {
            correlationId = context.TraceIdentifier;
        }

        context.TraceIdentifier = correlationId;
        context.Response.Headers[Header] = correlationId;

        await next(context);
    }
}
