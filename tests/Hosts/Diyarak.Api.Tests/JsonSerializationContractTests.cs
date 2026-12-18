using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class JsonSerializationContractTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Health_Live_Response_Uses_CamelCase_Property_Names()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/live");

        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        Assert.True(root.TryGetProperty("status", out _), "Expected camelCase 'status' property");
        Assert.False(root.TryGetProperty("Status", out _), "PascalCase 'Status' should not appear");
    }

    [Fact]
    public async Task Health_Live_Returns_Application_Json_Content_Type()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/live");

        response.EnsureSuccessStatusCode();
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Error_Response_Contains_RFC7807_Fields()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/nonexistent-route");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        Assert.True(root.TryGetProperty("status", out JsonElement status));
        Assert.Equal(404, status.GetInt32());
        Assert.True(root.TryGetProperty("title", out _));
        Assert.True(root.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Unsupported_Media_Type_Returns_415_On_Protected_Endpoint()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());
        var content = new StringContent("plain text", Encoding.UTF8, "text/plain");

        HttpResponseMessage response = await client.PostAsync("/api/market/properties", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Json_Content_Type_Accepted_On_Protected_Endpoint()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());
        var content = new StringContent("{}", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.PostAsync("/api/market/properties", content);

        Assert.NotEqual(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Health_Response_Entries_Use_CamelCase()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health/live");

        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync();

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        Assert.True(root.TryGetProperty("entries", out JsonElement entries));
        Assert.Equal(JsonValueKind.Object, entries.ValueKind);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
