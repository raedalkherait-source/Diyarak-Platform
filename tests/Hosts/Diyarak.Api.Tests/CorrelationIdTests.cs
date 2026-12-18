using System.Net;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class CorrelationIdTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Response_includes_correlation_id_when_not_supplied()
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("X-Correlation-ID"));
        string correlationId = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.False(string.IsNullOrWhiteSpace(correlationId));
    }

    [Fact]
    public async Task Response_echoes_supplied_correlation_id()
    {
        using HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("X-Correlation-ID", "test-correlation-123");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string actual = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.Equal("test-correlation-123", actual);
    }

    [Fact]
    public async Task Overlong_correlation_id_is_replaced()
    {
        using HttpClient client = _factory.CreateClient();
        string overlong = new('x', 65);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("X-Correlation-ID", overlong);

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string actual = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.NotEqual(overlong, actual);
        Assert.True(actual.Length <= 64);
    }

    [Fact]
    public async Task Correlation_id_at_max_length_is_accepted()
    {
        using HttpClient client = _factory.CreateClient();
        string maxLength = new('a', 64);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("X-Correlation-ID", maxLength);

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string actual = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.Equal(maxLength, actual);
    }

    [Fact]
    public async Task Correlation_id_appears_in_problem_details_trace_id()
    {
        using HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/nonexistent-route");
        request.Headers.Add("X-Correlation-ID", "trace-me-456");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains("trace-me-456", body);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
