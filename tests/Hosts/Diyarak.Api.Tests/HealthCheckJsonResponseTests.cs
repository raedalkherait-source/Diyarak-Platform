using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class HealthCheckJsonResponseTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Health_response_is_json()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");

        string contentType = response.Content.Headers.ContentType?.MediaType ?? "";
        Assert.Equal("application/json", contentType);
    }

    [Fact]
    public async Task Health_response_contains_status_field()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");
        JsonDocument doc = await response.Content.ReadFromJsonAsync<JsonDocument>()
            ?? throw new InvalidOperationException("Response was null");

        Assert.True(doc.RootElement.TryGetProperty("status", out JsonElement status));
        string[] validStatuses = ["Healthy", "Degraded", "Unhealthy"];
        Assert.Contains(status.GetString(), validStatuses);
    }

    [Fact]
    public async Task Health_response_contains_totalDuration()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");
        JsonDocument doc = await response.Content.ReadFromJsonAsync<JsonDocument>()
            ?? throw new InvalidOperationException("Response was null");

        Assert.True(doc.RootElement.TryGetProperty("totalDuration", out JsonElement duration));
        Assert.True(duration.GetDouble() >= 0);
    }

    [Fact]
    public async Task Health_response_contains_entries_object()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");
        JsonDocument doc = await response.Content.ReadFromJsonAsync<JsonDocument>()
            ?? throw new InvalidOperationException("Response was null");

        Assert.True(doc.RootElement.TryGetProperty("entries", out JsonElement entries));
        Assert.Equal(JsonValueKind.Object, entries.ValueKind);
    }

    [Fact]
    public async Task Health_entry_contains_status_and_duration()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");
        JsonDocument doc = await response.Content.ReadFromJsonAsync<JsonDocument>()
            ?? throw new InvalidOperationException("Response was null");

        JsonElement entries = doc.RootElement.GetProperty("entries");
        foreach (JsonProperty entry in entries.EnumerateObject())
        {
            Assert.True(entry.Value.TryGetProperty("status", out _),
                $"Entry '{entry.Name}' missing status");
            Assert.True(entry.Value.TryGetProperty("duration", out _),
                $"Entry '{entry.Name}' missing duration");
        }
    }

    [Fact]
    public async Task Health_response_uses_camelCase()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Contains("\"status\"", body);
        Assert.Contains("\"totalDuration\"", body);
        Assert.Contains("\"entries\"", body);
        Assert.DoesNotContain("\"Status\"", body);
        Assert.DoesNotContain("\"TotalDuration\"", body);
        Assert.DoesNotContain("\"Entries\"", body);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
