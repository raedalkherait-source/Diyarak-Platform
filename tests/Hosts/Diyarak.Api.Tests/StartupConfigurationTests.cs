using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class StartupConfigurationTests
{
    [Fact]
    public void Missing_connection_string_throws_on_startup()
    {
        var factory = new NoConnectionStringFactory();
        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Fact]
    public void Empty_connection_string_throws_on_startup()
    {
        var factory = new MissingConnectionStringFactory();
        var exception = Assert.ThrowsAny<ArgumentException>(() => factory.CreateClient());
        Assert.Contains("connectionString", exception.Message);
    }

    [Fact]
    public void Valid_configuration_starts_successfully()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        Assert.NotNull(client);
    }

    [Fact]
    public async Task Health_live_returns_200_with_valid_config()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Root_endpoint_returns_service_info()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/");
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal("Diyarak.Api", json.GetProperty("service").GetString());
        Assert.Equal("Running", json.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Version_endpoint_returns_runtime_info()
    {
        using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/version");
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.True(json.TryGetProperty("version", out _));
        Assert.True(json.TryGetProperty("environment", out _));
        Assert.True(json.TryGetProperty("dotnetVersion", out _));
    }

    private sealed class NoConnectionStringFactory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:Enabled"] = "false",
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(TestApiFactoryBase.RegisterDefaultStubs);
        }
    }

    private sealed class MissingConnectionStringFactory : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = null,
                    ["Authentication:Enabled"] = "false",
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(TestApiFactoryBase.RegisterDefaultStubs);
        }
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
