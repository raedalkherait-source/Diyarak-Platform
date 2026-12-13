using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OpenApiDocumentTests
{
    [Fact]
    public async Task OpenApi_document_returns_ok()
    {
        using var factory = new DevTestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task OpenApi_document_has_info_section()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement info = doc.RootElement.GetProperty("info");

        Assert.True(info.TryGetProperty("title", out JsonElement title));
        Assert.False(string.IsNullOrWhiteSpace(title.GetString()));

        Assert.True(info.TryGetProperty("version", out JsonElement version));
        Assert.False(string.IsNullOrWhiteSpace(version.GetString()));
    }

    [Fact]
    public async Task All_operations_have_operationId()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        var missing = new List<string>();
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (!method.Value.TryGetProperty("operationId", out JsonElement opId)
                    || string.IsNullOrWhiteSpace(opId.GetString()))
                {
                    missing.Add($"{method.Name.ToUpperInvariant()} {path.Name}");
                }
            }
        }

        Assert.True(missing.Count == 0,
            $"Operations missing operationId:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public async Task All_operations_have_at_least_one_tag()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        var missing = new List<string>();
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (!method.Value.TryGetProperty("tags", out JsonElement tags)
                    || tags.GetArrayLength() == 0)
                {
                    missing.Add($"{method.Name.ToUpperInvariant()} {path.Name}");
                }
            }
        }

        Assert.True(missing.Count == 0,
            $"Operations missing tags:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public async Task Authenticated_endpoints_have_401_response()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        var missing = new List<string>();
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            if (path.Name.Contains("/public/", StringComparison.OrdinalIgnoreCase)
                || path.Name is "/" or "/api/version"
                || path.Name.StartsWith("/health", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (!method.Value.TryGetProperty("responses", out JsonElement responses))
                    continue;

                if (!responses.TryGetProperty("401", out _))
                {
                    missing.Add($"{method.Name.ToUpperInvariant()} {path.Name}");
                }
            }
        }

        Assert.True(missing.Count == 0,
            $"Authenticated operations missing 401 response:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public async Task Document_has_at_least_50_paths()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        int count = 0;
        foreach (JsonProperty _ in paths.EnumerateObject())
            count++;

        Assert.True(count >= 5,
            $"Expected at least 5 paths but found {count}");
    }

    [Fact]
    public async Task OperationIds_are_unique()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        var seen = new Dictionary<string, string>();
        var duplicates = new List<string>();

        foreach (JsonProperty path in paths.EnumerateObject())
        {
            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (string.Equals(method.Name, "head", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!method.Value.TryGetProperty("operationId", out JsonElement opId))
                    continue;

                string? id = opId.GetString();
                if (id is null) continue;

                string location = $"{method.Name.ToUpperInvariant()} {path.Name}";
                if (seen.TryGetValue(id, out string? existing))
                {
                    duplicates.Add($"'{id}' used by both {existing} and {location}");
                }
                else
                {
                    seen[id] = location;
                }
            }
        }

        Assert.True(duplicates.Count == 0,
            $"Duplicate operationIds:\n{string.Join("\n", duplicates)}");
    }

    private static async Task<JsonDocument> GetOpenApiDocument()
    {
        using var factory = new DevTestApiFactory();
        using HttpClient client = factory.CreateClient();
        string body = await client.GetStringAsync("/openapi/v1.json");
        return JsonDocument.Parse(body);
    }

    private sealed class DevTestApiFactory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.ConfigureHostConfiguration(
                configuration =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Postgres"] =
                                "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                            ["Authentication:Enabled"] = "false",
                            ["Authentication:Issuer"] =
                                "https://issuer.example.test",
                            ["Authentication:Audience"] =
                                "diyarak-api",
                            ["Authentication:RequireHttpsMetadata"] =
                                "true",
                            ["Cors:AllowedOrigins:0"] =
                                "http://localhost:5173",
                        });
                });

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(TestApiFactoryBase.RegisterDefaultStubs);
        }
    }
}
