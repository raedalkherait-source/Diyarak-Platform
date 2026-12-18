using System.Net;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class KestrelServerLimitsTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private sealed class TestApiFactory : TestApiFactoryBase;

    [Fact]
    public async Task Small_request_body_is_accepted()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());
        byte[] body = new byte[1024];

        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/octet-stream");
        HttpResponseMessage response = await client.PostAsync("/health/live", content);

        Assert.NotEqual(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Request_with_many_headers_within_limit_succeeds()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        for (int i = 0; i < 40; i++)
            request.Headers.TryAddWithoutValidation($"X-Custom-{i}", $"value-{i}");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode,
            $"Expected success with 40 headers but got {(int)response.StatusCode}");
    }

    [Fact]
    public async Task Health_live_endpoint_confirms_server_started()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Large_header_value_within_total_limit_is_accepted()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        string largeValue = new('A', 8192); // 8 KB < 32 KB total limit
        request.Headers.TryAddWithoutValidation("X-Large-Header", largeValue);

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode,
            $"Expected success with 8KB header but got {(int)response.StatusCode}");
    }

    [Fact]
    public async Task Response_includes_security_headers_on_healthy_endpoint()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/health/live");

        Assert.True(response.Headers.Contains("X-Content-Type-Options"),
            "Expected X-Content-Type-Options header");
        Assert.True(response.Headers.Contains("X-Frame-Options"),
            "Expected X-Frame-Options header");
    }
}
