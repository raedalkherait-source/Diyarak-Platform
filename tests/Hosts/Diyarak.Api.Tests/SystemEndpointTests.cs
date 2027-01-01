using System.Net;
using System.Net.Http.Json;
using Diyarak.Market.Application.Moderation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SystemEndpointTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Version_returns_200_with_expected_fields()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<VersionResponse>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrEmpty(body.Version));
        Assert.False(string.IsNullOrEmpty(body.Environment));
        Assert.False(string.IsNullOrEmpty(body.DotnetVersion));
    }

    [Fact]
    public async Task Health_returns_200_or_503()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable,
            $"Expected 200 or 503 but got {(int)response.StatusCode}");
        string body = await response.Content.ReadAsStringAsync();
        Assert.NotEmpty(body);
    }

    [Fact]
    public async Task Codes_that_do_not_go_out_fail_their_own_address_only()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/sign-in");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("signInCodes", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        Assert.DoesNotContain("signInCodes", await client.GetStringAsync("/health/live"), StringComparison.Ordinal);
        Assert.DoesNotContain("signInCodes", await (await client.GetAsync("/health")).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("signInCodes", await (await client.GetAsync("/health/ready")).Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_monitor_s_visits_are_recorded_now_and_then()
    {
        HttpClient client = _factory.CreateClient();
        var store = (StubSystemStatusStore)_factory.Services.GetRequiredService<ISystemStatusStore>();
        async Task<HttpStatusCode> AskAsync(string path, string? agent)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (agent is not null)
                request.Headers.UserAgent.ParseAdd(agent);
            using HttpResponseMessage response = await client.SendAsync(request);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await AskAsync("/health/sign-in", "curl/8.5.0"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await AskAsync("/health/sign-in", null));
        Assert.Empty(store.MonitorVisits);

        // The answer is the same, whoever asks.
        DateTimeOffset before = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await AskAsync("/health/sign-in", SiteMonitorVisits.Agent));
        BackupState visit = Assert.Single(store.MonitorVisits);
        Assert.InRange(visit.SucceededAt, before, DateTimeOffset.UtcNow);
        Assert.Equal(RecordSiteMonitorVisitUseCase.SilentAfter, visit.DueAt - visit.SucceededAt);

        await AskAsync("/health/sign-in", SiteMonitorVisits.Agent);
        await AskAsync("/health/ready", SiteMonitorVisits.Agent);
        Assert.Single(store.MonitorVisits);
    }

    [Fact]
    public async Task Health_live_returns_200()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_ready_returns_200_or_503()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/ready");

        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable,
            $"Expected 200 or 503 but got {(int)response.StatusCode}");
    }

    [Fact]
    public async Task Root_returns_200_with_service_info()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Diyarak.Api", body);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;

    private sealed record VersionResponse(string Version, string Environment, string DotnetVersion);
}
