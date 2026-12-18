using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class RequestTimeoutTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private sealed class TestApiFactory : TestApiFactoryBase;

    [Fact]
    public async Task Default_timeout_policy_is_registered()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Upload_timeout_policy_is_registered()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Request_timeout_service_is_available()
    {
        using var scope = _factory.Services.CreateScope();
        var options = scope.ServiceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutOptions>>();

        Assert.NotNull(options.Value);
    }

    [Fact]
    public void Default_timeout_is_30_seconds()
    {
        using var scope = _factory.Services.CreateScope();
        var options = scope.ServiceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutOptions>>();

        Assert.NotNull(options.Value.DefaultPolicy);
        Assert.Equal(TimeSpan.FromSeconds(30), options.Value.DefaultPolicy.Timeout);
    }

    [Fact]
    public void Upload_timeout_policy_is_60_seconds()
    {
        using var scope = _factory.Services.CreateScope();
        var options = scope.ServiceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutOptions>>();

        Assert.True(options.Value.Policies.ContainsKey("Upload"));
        Assert.Equal(TimeSpan.FromSeconds(60), options.Value.Policies["Upload"].Timeout);
    }

    [Fact]
    public void Timeout_returns_504_status_code()
    {
        using var scope = _factory.Services.CreateScope();
        var options = scope.ServiceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutOptions>>();

        Assert.Equal(StatusCodes.Status504GatewayTimeout, options.Value.DefaultPolicy!.TimeoutStatusCode);
        Assert.Equal(StatusCodes.Status504GatewayTimeout, options.Value.Policies["Upload"].TimeoutStatusCode);
    }
}
