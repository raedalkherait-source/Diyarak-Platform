using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ErrorHandlingTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task NotFound_error_returns_problem_details_with_404()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(404, problem.Status);
        Assert.Equal("Not Found", problem.Title);
    }

    [Fact]
    public async Task NotFound_problem_details_contains_traceId()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.True(problem.Extensions.ContainsKey("traceId"), "ProblemDetails should contain traceId");
    }

    [Fact]
    public async Task Unauthenticated_request_to_protected_endpoint_returns_401()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Problem_details_has_application_problem_json_content_type()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Nonexistent_route_returns_404()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/does-not-exist-anywhere");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Error_response_includes_correlation_id_header()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");

        Assert.True(response.Headers.Contains("X-Correlation-ID"));
    }

    [Fact]
    public async Task Error_response_includes_security_headers()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");

        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
        Assert.True(response.Headers.Contains("X-Frame-Options"));
        Assert.True(response.Headers.Contains("Referrer-Policy"));
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
