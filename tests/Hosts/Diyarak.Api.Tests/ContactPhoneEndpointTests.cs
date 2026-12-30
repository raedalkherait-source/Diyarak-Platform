using System.Net;
using System.Net.Http.Json;
using Diyarak.Market.Application;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ContactPhoneEndpointTests
{
    private const string Path = "/api/market/contact-phone";

    [Fact]
    public async Task Everybody_sets_and_reads_only_their_own_number()
    {
        using var factory = new Factory();
        using HttpClient one = factory.ClientFor(Guid.NewGuid()), other = factory.ClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NoContent, (await one.PutAsJsonAsync(Path, new { phoneNumber = "+963912345678" })).StatusCode);
        using HttpResponseMessage mine = await one.GetAsync(Path);

        Assert.Equal("no-store", mine.Headers.CacheControl?.ToString());
        Assert.Equal("""{"phoneNumber":"+963912345678"}""", await mine.Content.ReadAsStringAsync());
        Assert.Equal("""{"phoneNumber":null}""", await other.GetStringAsync(Path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0912345678")]
    [InlineData("name@example.test")]
    public async Task Only_an_international_number_is_kept(string? phoneNumber)
    {
        using var factory = new Factory();
        using HttpClient client = factory.ClientFor(Guid.NewGuid());

        using HttpResponseMessage refused = await client.PutAsJsonAsync(Path, new { phoneNumber });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("market.contact_phone.invalid", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(factory.Phones.Numbers);
    }

    [Fact]
    public async Task Nobody_reads_or_sets_one_without_an_account()
    {
        using var factory = new Factory();
        using HttpClient visitor = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PutAsJsonAsync(Path, new { phoneNumber = "+963912345678" })).StatusCode);
    }

    private sealed class Factory : TestApiFactoryBase
    {
        public InMemoryContactPhones Phones { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IContactPhoneRepository>();
            services.AddSingleton<IContactPhoneRepository>(Phones);
            services.RemoveAll<IContactPhoneLookup>();
            services.AddSingleton<IContactPhoneLookup>(Phones);
        }
    }
}

internal sealed class InMemoryContactPhones : IContactPhoneRepository
{
    public Dictionary<Guid, PhoneNumber> Numbers { get; } = [];

    public Task<PhoneNumber?> FindContactPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Numbers.GetValueOrDefault(userId));

    public Task SetAsync(Guid userId, PhoneNumber phoneNumber, CancellationToken cancellationToken = default)
    {
        Numbers[userId] = phoneNumber;
        return Task.CompletedTask;
    }
}
