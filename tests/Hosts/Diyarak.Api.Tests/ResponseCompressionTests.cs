using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ResponseCompressionTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Brotli_is_preferred_over_gzip()
    {
        using var client = CreateRawClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip", 0.5));
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br", 1.0));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("br", response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Gzip_returned_when_brotli_not_accepted()
    {
        using var client = CreateRawClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("gzip", response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task No_compression_when_no_accept_encoding()
    {
        using var client = CreateRawClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Compressed_response_is_decompressible()
    {
        using var client = CreateRawClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        HttpResponseMessage response = await client.SendAsync(request);
        Assert.Contains("gzip", response.Content.Headers.ContentEncoding);

        byte[] compressed = await response.Content.ReadAsByteArrayAsync();
        await using var ms = new MemoryStream(compressed);
        await using var gzip = new GZipStream(ms, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        string json = await reader.ReadToEndAsync();

        Assert.Contains("version", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Vary_header_includes_accept_encoding()
    {
        using var client = CreateRawClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(
            response.Headers.TryGetValues("Vary", out var values),
            "Vary header missing");
        Assert.Contains(values, v => v.Contains("Accept-Encoding", StringComparison.OrdinalIgnoreCase));
    }

    private HttpClient CreateRawClient()
    {
        var handler = _factory.Server.CreateHandler();
        return new HttpClient(handler) { BaseAddress = _factory.Server.BaseAddress };
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
