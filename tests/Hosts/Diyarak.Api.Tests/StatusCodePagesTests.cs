using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class StatusCodePagesTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Nonexistent_route_returns_problem_details_404()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/this-route-does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(404, problem.Status);
        Assert.Equal("Not Found", problem.Title);
        Assert.Equal("The requested resource was not found.", problem.Detail);
    }

    [Fact]
    public async Task Nonexistent_route_problem_contains_traceId()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/nonexistent-path");
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }

    [Fact]
    public async Task Unsupported_media_type_returns_problem_details_415()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());
        var content = new StringContent("<xml/>", System.Text.Encoding.UTF8, "application/xml");

        HttpResponseMessage response = await client.PostAsync("/api/market/properties", content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(415, problem.Status);
    }

    [Fact]
    public async Task Status_code_pages_problem_detail_has_correct_structure()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/no-such-endpoint/at-all");
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.NotNull(problem.Title);
        Assert.NotNull(problem.Status);
        Assert.True(problem.Extensions.ContainsKey("traceId"), "Must include traceId for correlation");
        Assert.NotNull(problem.Extensions["traceId"]);
    }

    [Fact]
    public async Task Unauthenticated_nonexistent_route_still_returns_404()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/completely-unknown-endpoint");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
