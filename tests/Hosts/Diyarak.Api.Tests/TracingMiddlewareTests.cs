using System.Diagnostics;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class TracingMiddlewareTests : IDisposable
{
    private const string HostingSourceName = "Microsoft.AspNetCore";

    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Activity_is_started_for_request()
    {
        Activity activity = await CaptureServerActivityAsync("/api/version");

        Assert.Equal(Diagnostics.ServiceName, activity.Source.Name);
    }

    [Fact]
    public async Task Activity_includes_http_method_tag()
    {
        Activity activity = await CaptureServerActivityAsync("/api/version");

        Assert.Equal("GET", activity.GetTagItem("http.method"));
    }

    [Fact]
    public async Task Activity_includes_url_tag()
    {
        Activity activity = await CaptureServerActivityAsync("/api/version");

        Assert.Equal("/api/version", activity.GetTagItem("http.url"));
    }

    [Fact]
    public async Task Activity_includes_status_code_tag()
    {
        Activity activity = await CaptureServerActivityAsync("/api/version");

        Assert.Equal(200, activity.GetTagItem("http.status_code"));
    }

    [Fact]
    public async Task Activity_sets_error_status_for_4xx()
    {
        Activity activity = await CaptureServerActivityAsync("/api/market/agency");

        Assert.Equal(401, activity.GetTagItem("http.status_code"));
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
    }

    [Fact]
    public async Task Activity_kind_is_server()
    {
        Activity activity = await CaptureServerActivityAsync("/api/version");

        Assert.Equal(ActivityKind.Server, activity.Kind);
    }

    // The ActivitySource is static, so a listener also sees requests from test classes running in
    // parallel. Each request carries its own trace id, and only the activity with that id is accepted.
    // Listening to the hosting source makes ASP.NET Core honour the incoming traceparent header.
    private async Task<Activity> CaptureServerActivityAsync(string path)
    {
        ActivityTraceId traceId = ActivityTraceId.CreateRandom();
        TaskCompletionSource<Activity> stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is Diagnostics.ServiceName or HostingSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.Source.Name == Diagnostics.ServiceName && activity.TraceId == traceId)
                {
                    stopped.TrySetResult(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");

        using HttpResponseMessage response = await client.SendAsync(request);

        return await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
