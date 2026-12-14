using System.Net;
using System.Net.Http.Json;
using Diyarak.Market.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class GlobalExceptionHandlerTests : IDisposable
{
    private readonly ThrowingApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Unhandled_exception_returns_500_problem_details()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(500, problem.Status);
        Assert.Equal("An unexpected error occurred", problem.Title);
    }

    [Fact]
    public async Task Unhandled_exception_response_has_problem_json_content_type()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties");

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unhandled_exception_response_has_rfc9110_type()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties");

        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.6.1", problem.Type);
    }

    [Fact]
    public async Task Unhandled_exception_does_not_leak_exception_details()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/properties");
        string content = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("deliberate failure", content);
        Assert.DoesNotContain("InvalidOperationException", content);
    }

    private sealed class ThrowingApiFactory : TestApiFactoryBase
    {
        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IMarketPropertyRepository>();
            services.AddSingleton<IMarketPropertyRepository>(new ThrowingPropertyRepository());
        }
    }

    private sealed class ThrowingPropertyRepository : IMarketPropertyRepository
    {
        public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("deliberate failure");

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("deliberate failure");

        public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("deliberate failure");

        public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("deliberate failure");
    }
}
