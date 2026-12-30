using System.Net;
using System.Text;
using Xunit;

namespace Diyarak.Api.Tests;

/// <summary>Text that cannot be stored is the sender's mistake, not a failure of the server (ADR-0160).</summary>
public sealed class UnstorableTextTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("/api/market/public/listings?city=a%00b")]
    [InlineData("/api/market/public/offplan?governorate=%00")]
    [InlineData("/api/market/public/contractors?governorate=%00")]
    [InlineData("/api/market/public/contractors?q=%00")]
    public async Task Nul_in_a_query_value_is_refused(string path)
    {
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    // Text that only shows an escaped percent sign is ordinary text.
    [InlineData("/api/market/public/contractors?governorate=%2500")]
    // Far past the end there is nothing, however far.
    [InlineData("/api/market/public/contractors?page=2147483647")]
    [InlineData("/api/market/public/reviews?subjectId=11111111-1111-1111-1111-111111111111&page=2147483647")]
    public async Task Odd_but_harmless_values_are_answered(string path)
    {
        using HttpClient client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }

    [Theory]
    // Bound to a type.
    [InlineData("/api/market/saved-searches", """{"name":"a\u0000b","query":"city=x"}""")]
    [InlineData("/api/market/saved-searches", """{"name":"\ud800","query":"city=x"}""")]
    [InlineData("/api/market/contractor", """{"name":"Contractor","governorate":"x\u0000","specialty":"Painting","email":"u963944111222@example.test"}""")]
    // Read by a parser.
    [InlineData("/api/market/properties", """{"category":"Apartment","address":{"city":"a\u0000b"}}""")]
    [InlineData("/api/market/properties", """{"category":"Apartment","address":{"city":"\ud800"}}""")]
    [InlineData("/api/market/properties", """{"category":"\ud800","address":{"city":"x"}}""")]
    public async Task Text_that_cannot_be_stored_is_refused(string path, string json)
    {
        using HttpClient client = _factory.ClientFor(Guid.NewGuid());
        using var body = new StringContent(json, Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(path, body)).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
