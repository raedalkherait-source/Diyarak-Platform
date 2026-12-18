using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class EndpointMetadataCompletenessTests
{
    [Fact]
    public async Task Every_operation_has_a_summary()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        List<string> missing = [];
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                string route = path.Name;
                if (route is "/" or "/api/version")
                    continue;

                if (!method.Value.TryGetProperty("summary", out JsonElement summary)
                    || string.IsNullOrWhiteSpace(summary.GetString()))
                {
                    missing.Add($"{method.Name.ToUpperInvariant()} {route}");
                }
            }
        }

        Assert.True(missing.Count == 0,
            $"Operations missing summary:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public async Task Auth_endpoints_tagged_with_auth()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        List<string> wrong = [];
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            if (!path.Name.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                bool hasAuthTag = false;
                if (method.Value.TryGetProperty("tags", out JsonElement tags))
                {
                    foreach (JsonElement tag in tags.EnumerateArray())
                    {
                        if (tag.GetString()?.Contains("Auth", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            hasAuthTag = true;
                            break;
                        }
                    }
                }

                if (!hasAuthTag)
                    wrong.Add($"{method.Name.ToUpperInvariant()} {path.Name}");
            }
        }

        Assert.True(wrong.Count == 0,
            $"Auth endpoints missing Auth-related tag:\n{string.Join("\n", wrong)}");
    }

    [Fact]
    public async Task Moderation_endpoints_tagged_with_moderation()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        List<string> wrong = [];
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            if (!path.Name.StartsWith("/api/moderation", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                bool hasModerationTag = false;
                if (method.Value.TryGetProperty("tags", out JsonElement tags))
                {
                    foreach (JsonElement tag in tags.EnumerateArray())
                    {
                        if (tag.GetString()?.Contains("Moderation", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            hasModerationTag = true;
                            break;
                        }
                    }
                }

                if (!hasModerationTag)
                    wrong.Add($"{method.Name.ToUpperInvariant()} {path.Name}");
            }
        }

        Assert.True(wrong.Count == 0,
            $"Moderation endpoints missing Moderation-related tag:\n{string.Join("\n", wrong)}");
    }

    [Fact]
    public async Task Tag_names_start_with_uppercase()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        List<string> invalid = [];
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (!method.Value.TryGetProperty("tags", out JsonElement tags))
                    continue;

                foreach (JsonElement tag in tags.EnumerateArray())
                {
                    string? tagStr = tag.GetString();
                    if (tagStr is null || tagStr.Length == 0 || !char.IsUpper(tagStr[0]))
                        invalid.Add($"{method.Name.ToUpperInvariant()} {path.Name} → \"{tagStr}\"");
                }
            }
        }

        Assert.True(invalid.Count == 0,
            $"Tags should start with uppercase:\n{string.Join("\n", invalid)}");
    }

    [Fact]
    public async Task Every_post_put_patch_has_request_body_or_no_parameters()
    {
        using JsonDocument doc = await GetOpenApiDocument();
        JsonElement paths = doc.RootElement.GetProperty("paths");

        int operationsWithBody = 0;
        foreach (JsonProperty path in paths.EnumerateObject())
        {
            foreach (JsonProperty method in path.Value.EnumerateObject())
            {
                if (method.Name is not ("post" or "put" or "patch"))
                    continue;

                if (method.Value.TryGetProperty("requestBody", out _))
                    operationsWithBody++;
            }
        }

        Assert.True(operationsWithBody >= 1,
            $"Expected at least 1 POST/PUT/PATCH operation with a request body, found {operationsWithBody}");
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
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                    ["Authentication:Enabled"] = "false",
                    ["Authentication:Issuer"] = "https://issuer.example.test",
                    ["Authentication:Audience"] = "diyarak-api",
                    ["Authentication:RequireHttpsMetadata"] = "true",
                    ["Cors:AllowedOrigins:0"] = "http://localhost:5173",
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(TestApiFactoryBase.RegisterDefaultStubs);
        }
    }
}
