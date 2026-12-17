using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class RequestDecompressionTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Gzip_compressed_body_is_accepted()
    {
        using var client = CreateRawClient();
        byte[] compressed = CompressGzip("""{"phone":"+963911000000"}""");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/phone/request");
        request.Content = new ByteArrayContent(compressed);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Content.Headers.ContentEncoding.Add("gzip");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Brotli_compressed_body_is_accepted()
    {
        using var client = CreateRawClient();
        byte[] compressed = CompressBrotli("""{"phone":"+963911000000"}""");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/phone/request");
        request.Content = new ByteArrayContent(compressed);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Content.Headers.ContentEncoding.Add("br");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Deflate_compressed_body_is_accepted()
    {
        using var client = CreateRawClient();
        byte[] compressed = CompressDeflate("""{"phone":"+963911000000"}""");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/phone/request");
        request.Content = new ByteArrayContent(compressed);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Content.Headers.ContentEncoding.Add("deflate");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Uncompressed_body_still_works()
    {
        using var client = CreateRawClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/phone/request");
        request.Content = new StringContent("""{"phone":"+963911000000"}""", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Corrupted_gzip_body_returns_error()
    {
        using var client = CreateRawClient();
        byte[] corrupted = [0x1f, 0x8b, 0x00, 0x00, 0xFF, 0xFF];

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/phone/request");
        request.Content = new ByteArrayContent(corrupted);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Content.Headers.ContentEncoding.Add("gzip");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(
            (int)response.StatusCode >= 400,
            $"Expected an error status code, got {response.StatusCode}");
    }

    private HttpClient CreateRawClient()
    {
        var handler = _factory.Server.CreateHandler();
        return new HttpClient(handler) { BaseAddress = _factory.Server.BaseAddress };
    }

    private static byte[] CompressGzip(string data)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(data);
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Fastest))
            gz.Write(bytes);
        return ms.ToArray();
    }

    private static byte[] CompressBrotli(string data)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(data);
        using var ms = new MemoryStream();
        using (var br = new BrotliStream(ms, CompressionLevel.Fastest))
            br.Write(bytes);
        return ms.ToArray();
    }

    private static byte[] CompressDeflate(string data)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(data);
        using var ms = new MemoryStream();
        using (var df = new DeflateStream(ms, CompressionLevel.Fastest))
            df.Write(bytes);
        return ms.ToArray();
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
