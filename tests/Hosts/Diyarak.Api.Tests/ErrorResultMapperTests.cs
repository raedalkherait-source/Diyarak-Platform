using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ErrorResultMapperTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("/api/market/properties/00000000-0000-0000-0000-000000000099", HttpStatusCode.NotFound, "Not Found")]
    public async Task Error_type_maps_to_expected_status_code(string path, HttpStatusCode expected, string expectedTitle)
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync(path);

        Assert.Equal(expected, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)expected, problem.Status);
        Assert.Equal(expectedTitle, problem.Title);
    }

    [Fact]
    public async Task Problem_details_contains_error_code_extension()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.True(problem.Extensions.ContainsKey("code"), "ProblemDetails should contain 'code' extension");
    }

    [Fact]
    public async Task Problem_details_contains_traceId_extension()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.True(problem.Extensions.ContainsKey("traceId"), "ProblemDetails should contain 'traceId' extension");
        Assert.NotNull(problem.Extensions["traceId"]);
        Assert.NotEmpty(problem.Extensions["traceId"]!.ToString()!);
    }

    [Fact]
    public async Task Problem_details_has_detail_field()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.False(string.IsNullOrEmpty(problem.Detail), "ProblemDetails.Detail should not be empty");
    }

    [Fact]
    public async Task Validation_error_returns_400()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties?page=-1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Equal("Bad Request", problem.Title);
    }

    [Fact]
    public async Task Error_response_content_type_is_problem_json()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties/00000000-0000-0000-0000-000000000099");

        Assert.NotNull(response.Content.Headers.ContentType);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType.MediaType);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
