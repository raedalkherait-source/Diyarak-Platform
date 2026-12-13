using System.Diagnostics;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class TracingMiddlewareTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Activity_is_started_for_request()
    {
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        Activity? captured = null;
        using var subscription = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = activity => captured = activity,
        };
        ActivitySource.AddActivityListener(subscription);

        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/api/version");

        Assert.NotNull(captured);
    }

    [Fact]
    public async Task Activity_includes_http_method_tag()
    {
        Activity? stopped = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => stopped = activity,
        };
        ActivitySource.AddActivityListener(listener);

        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/api/version");

        Assert.NotNull(stopped);
        Assert.Equal("GET", stopped.GetTagItem("http.method"));
    }

    [Fact]
    public async Task Activity_includes_url_tag()
    {
        Activity? stopped = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => stopped = activity,
        };
        ActivitySource.AddActivityListener(listener);

        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/api/version");

        Assert.NotNull(stopped);
        Assert.Equal("/api/version", stopped.GetTagItem("http.url"));
    }

    [Fact]
    public async Task Activity_includes_status_code_tag()
    {
        Activity? stopped = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => stopped = activity,
        };
        ActivitySource.AddActivityListener(listener);

        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/api/version");

        Assert.NotNull(stopped);
        Assert.Equal(200, stopped.GetTagItem("http.status_code"));
    }

    [Fact]
    public async Task Activity_sets_error_status_for_4xx()
    {
        Activity? stopped = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.GetTagItem("http.url")?.ToString() == "/api/market/agency")
                    stopped = activity;
            },
        };
        ActivitySource.AddActivityListener(listener);

        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/api/market/agency");

        Assert.NotNull(stopped);
        Assert.Equal(401, stopped.GetTagItem("http.status_code"));
        Assert.Equal(ActivityStatusCode.Error, stopped.Status);
    }

    [Fact]
    public async Task Activity_kind_is_server()
    {
        Activity? stopped = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == Diagnostics.ServiceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => stopped = activity,
        };
        ActivitySource.AddActivityListener(listener);

        HttpClient client = _factory.CreateClient();

        await client.GetAsync("/api/version");

        Assert.NotNull(stopped);
        Assert.Equal(ActivityKind.Server, stopped.Kind);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
