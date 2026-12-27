using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ContractorEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task Anyone_reports_a_published_profile_but_only_moderators_decide()
    {
        using var factory = new TestApiFactory();
        Contractor draft = factory.SeedContractor(Guid.NewGuid());
        Contractor published = factory.SeedPublishedContractor(UserId);
        using HttpClient visitor = factory.CreateClient();
        using HttpClient owner = factory.ClientFor(UserId);

        Assert.Equal(HttpStatusCode.Accepted, (await visitor.PostAsJsonAsync($"/api/market/public/contractors/{published.Id}/reports", new { reason = "WrongPhone" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsJsonAsync($"/api/market/public/contractors/{published.Id}/reports", new { reason = "Abandoned" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.PostAsJsonAsync($"/api/market/public/contractors/{draft.Id}/reports", new { reason = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/moderation/contractors")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync($"/api/moderation/contractors/{published.Id}/suspend", new { note = "سبب" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"/api/market/contractor/{published.Id}/review-request", null)).StatusCode);
        Assert.True(published.IsPublished);
    }

    [Fact]
    public async Task List_public_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/contractors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task List_public_returns_published_contractors()
    {
        using var factory = new TestApiFactory();
        factory.SeedPublishedContractor(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/contractors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("Plumbing")]
    [InlineData("plumbing")]
    [InlineData("3")]
    public async Task List_public_filters_by_specialty_name_as_the_portal_sends_it(string specialty)
    {
        using var factory = new TestApiFactory();
        Contractor plumber = factory.SeedPublished(ContractorSpecialty.Plumbing, "Damascus");
        factory.SeedPublished(ContractorSpecialty.Painting, "Damascus");
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/contractors?specialty={specialty}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(plumber.Id, item.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_public_combines_governorate_and_specialty_and_ignores_unknown_specialties()
    {
        using var factory = new TestApiFactory();
        factory.SeedPublished(ContractorSpecialty.Plumbing, "Damascus");
        Contractor aleppoPlumber = factory.SeedPublished(ContractorSpecialty.Plumbing, "Aleppo");
        using HttpClient client = factory.CreateClient();

        using (JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/public/contractors?governorate=Aleppo&specialty=Plumbing")))
            Assert.Equal(aleppoPlumber.Id, Assert.Single(body.RootElement.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        using (JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/public/contractors?specialty=Astrology")))
            Assert.Equal(2, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task List_public_searches_by_word_and_says_the_ratings()
    {
        using var factory = new TestApiFactory();
        factory.SeedPublished(ContractorSpecialty.Plumbing, "Damascus");
        using HttpClient client = factory.CreateClient();

        JsonElement body = await client.GetFromJsonAsync<JsonElement>("/api/market/public/contractors?q=%20دهان%20%20المزة");
        Assert.Equal("دهان|المزة", factory.Contractors.Words);
        JsonElement item = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal(4.5, item.GetProperty("averageRating").GetDouble());
        Assert.Equal(2, item.GetProperty("reviewCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/market/public/contractors?q={new string('a', 101)}")).StatusCode);
    }

    [Fact]
    public async Task Get_public_returns_a_published_contractor_only()
    {
        using var factory = new TestApiFactory();
        Contractor published = factory.SeedPublished(ContractorSpecialty.Electrical, "Homs");
        Contractor draft = factory.SeedContractor(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/contractors/{published.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            Assert.Equal(published.Id, body.RootElement.GetProperty("id").GetGuid());
            Assert.Equal("Electrical", body.RootElement.GetProperty("specialty").GetString());
            Assert.Equal("Homs", body.RootElement.GetProperty("governorate").GetString());
            Assert.Equal("+963912345678", body.RootElement.GetProperty("phone").GetString());
            Assert.False(body.RootElement.TryGetProperty("ownerUserId", out _));
            Assert.False(body.RootElement.TryGetProperty("isPublished", out _));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/market/public/contractors/{draft.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/market/public/contractors/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/market/public/contractors/not-a-guid")).StatusCode);
    }

    [Fact]
    public async Task Get_mine_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/contractor");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_mine_not_found_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/contractor");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_contractor_returns_201()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/contractor",
            new { Name = "Test Contractor", Governorate = "Damascus", Specialty = "Plumbing", Phone = "+963912345678" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Contractor", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("Plumbing", body.RootElement.GetProperty("specialty").GetString());
        Assert.False(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Create_duplicate_returns_409()
    {
        using var factory = new TestApiFactory();
        factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/contractor",
            new { Name = "Another", Governorate = "Aleppo", Specialty = "Painting", Phone = "+963912345678" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_invalid_specialty_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/contractor",
            new { Name = "Test", Governorate = "Damascus", Specialty = "InvalidSpecialty", Phone = "+963912345678" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_mine_after_create_returns_200()
    {
        using var factory = new TestApiFactory();
        factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/contractor");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Contractor", body.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Toggle_publish_returns_200()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}/publish",
            new { Version = 1L, Publish = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.True(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Another_number_is_confirmed_by_a_code_before_it_is_published()
    {
        using var factory = new TestApiFactory();
        var contractor = Contractor.Create(
            Guid.NewGuid(), UserId, "Test Contractor", null, "Damascus", null, ContractorSpecialty.Painting, "+963944555666", DateTimeOffset.UtcNow);
        factory.Contractors.Items[contractor.Id] = contractor;
        using HttpClient owner = factory.ClientFor(UserId);
        string route = $"/api/market/contractor/{contractor.Id}";

        Assert.False(await IsConfirmedAsync());
        using HttpResponseMessage refused = await owner.PutAsJsonAsync($"{route}/publish", new { contractor.Version, Publish = true });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("market.contractor.phone_not_confirmed", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.Accepted, (await owner.PostAsync($"{route}/phone-code", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await owner.PostAsync($"{route}/phone-code", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"{route}/phone-confirmation", new { code = "000000" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"{route}/phone-confirmation", new { code = "123456" })).StatusCode);
        Assert.True(await IsConfirmedAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync($"{route}/phone-code", null)).StatusCode);

        async Task<bool> IsConfirmedAsync()
        {
            using JsonDocument body = JsonDocument.Parse(await owner.GetStringAsync("/api/market/contractor"));
            return body.RootElement.GetProperty("isPhoneConfirmed").GetBoolean();
        }
    }

    [Fact]
    public async Task Unpublishing_takes_the_profile_off_the_public_routes_at_once()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedPublishedContractor(UserId);
        using HttpClient visitor = factory.CreateClient();
        string profile = $"/api/market/public/contractors/{contractor.Id}";
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync(profile)).StatusCode);
        Assert.Contains(contractor.Id.ToString(), await visitor.GetStringAsync("/api/market/public/contractors"), StringComparison.Ordinal);

        using HttpClient owner = factory.ClientFor(UserId);
        HttpResponseMessage unpublished = await owner.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}/publish", new { contractor.Version, Publish = false });

        Assert.Equal(HttpStatusCode.OK, unpublished.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(profile)).StatusCode);
        Assert.DoesNotContain(contractor.Id.ToString(), await visitor.GetStringAsync("/api/market/public/contractors"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delete_unpublished_returns_204()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{contractor.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_of_a_profile_changed_meanwhile_returns_409_and_keeps_it()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        factory.Contractors.ChangedByAnotherRequest = true;
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{contractor.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("market.contractor.concurrent_modification", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.True(factory.Contractors.Items.ContainsKey(contractor.Id));
    }

    [Fact]
    public async Task Delete_published_returns_400()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedPublishedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{contractor.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Another_user_cannot_update_publish_or_delete_a_contractor()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        using HttpClient stranger = factory.ClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}",
            new { Version = 1L, Name = "Hijacked", Governorate = "Damascus", Specialty = "Plumbing", Phone = "+963912345678" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}/publish", new { Version = 1L, Publish = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/market/contractor/{contractor.Id}")).StatusCode);

        using HttpClient owner = factory.ClientFor(UserId);
        HttpResponseMessage mine = await owner.GetAsync("/api/market/contractor");
        using JsonDocument body = JsonDocument.Parse(await mine.Content.ReadAsStringAsync());
        Assert.NotEqual("Hijacked", body.RootElement.GetProperty("name").GetString());
        Assert.False(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Photos_of_the_work_are_the_owners_until_the_profile_is_public()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        var strangerId = Guid.NewGuid();
        factory.SeedContractor(strangerId);
        using HttpClient owner = factory.ClientFor(UserId);
        using HttpClient stranger = factory.ClientFor(strangerId);
        using HttpClient visitor = factory.CreateClient();
        string photos = $"/api/market/contractor/{contractor.Id}/photos";
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PostAsync(photos, Png())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync(photos, Png())).StatusCode);

        HttpResponseMessage added = await owner.PostAsync($"{photos}?photoId={id}", Png());
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Equal($"{photos}/{id}/content", added.Headers.Location?.ToString());
        Guid second = (await (await owner.PostAsync(photos, Png())).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("photoId").GetGuid();

        foreach (HttpClient other in new[] { stranger, visitor })
        {
            HttpStatusCode refused = other == visitor ? HttpStatusCode.Unauthorized : HttpStatusCode.NotFound;
            Assert.Equal(refused, (await other.GetAsync(photos)).StatusCode);
            Assert.Equal(refused, (await other.GetAsync($"{photos}/{id}/content")).StatusCode);
            Assert.Equal(refused, (await other.DeleteAsync($"{photos}/{id}")).StatusCode);
            Assert.Equal(refused, (await other.PutAsJsonAsync($"{photos}/order", new { photoIds = new[] { second, id } })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"/api/moderation/contractors/{contractor.Id}/photos/{id}/content")).StatusCode);
        Assert.Equal("image/png", (await owner.GetAsync($"{photos}/{id}/content")).Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync($"{photos}/order", new { photoIds = new[] { second, id } })).StatusCode);

        string open = $"/api/market/public/contractors/{contractor.Id}/photos/{id}";
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(open)).StatusCode);
        contractor.Publish();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync(open)).StatusCode);
        JsonElement body = await visitor.GetFromJsonAsync<JsonElement>($"/api/market/public/contractors/{contractor.Id}");
        Assert.Equal([second, id], body.GetProperty("photos").EnumerateArray().Select(photo => photo.GetProperty("photoId").GetGuid()));
        Assert.Equal(open, body.GetProperty("photos")[1].GetProperty("url").GetString());
        JsonElement list = await visitor.GetFromJsonAsync<JsonElement>("/api/market/public/contractors");
        Assert.Equal(second, list.GetProperty("items")[0].GetProperty("photos")[0].GetProperty("photoId").GetGuid());

        contractor.Unpublish();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(open)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"{photos}/{second}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync($"{photos}/{second}")).StatusCode);
    }

    private static ByteArrayContent Png()
    {
        var content = new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return content;
    }

    private sealed class PhotoFiles : IListingPhotoStorage
    {
        private readonly ConcurrentDictionary<string, byte[]> _files = new();

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default)
        {
            _files[key] = content.ToArray();
            return Task.CompletedTask;
        }

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(_files.TryGetValue(key, out byte[]? content) ? new MemoryStream(content) : null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            _files.TryRemove(key, out _);
            return Task.CompletedTask;
        }
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryContractorRepository _contractors = new();

        public InMemoryContractorRepository Contractors => _contractors;

        public Contractor SeedContractor(Guid ownerUserId)
        {
            var contractor = Contractor.Create(
                Guid.NewGuid(), ownerUserId, "Test Contractor", null,
                "Damascus", null, ContractorSpecialty.GeneralConstruction,
                "+963912345678", DateTimeOffset.UtcNow);
            _contractors.Items[contractor.Id] = contractor;
            return contractor;
        }

        public Contractor SeedPublishedContractor(Guid ownerUserId)
        {
            Contractor contractor = SeedContractor(ownerUserId);
            contractor.Publish();
            return contractor;
        }

        public Contractor SeedPublished(ContractorSpecialty specialty, string governorate)
        {
            var contractor = Contractor.Create(
                Guid.NewGuid(), Guid.NewGuid(), $"{specialty} {governorate}", null,
                governorate, null, specialty, "+963912345678", DateTimeOffset.UtcNow);
            contractor.Publish();
            _contractors.Items[contractor.Id] = contractor;
            return contractor;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IContractorRepository>();
            services.AddSingleton<IContractorRepository>(_contractors);
            services.RemoveAll<IContractorDirectoryQuery>();
            services.AddSingleton<IContractorDirectoryQuery>(_contractors);
            services.RemoveAll<IContractorPhotoRepository>();
            services.AddSingleton<IContractorPhotoRepository>(new ListingPhotoEndpointTests.InMemoryListingPhotoRepository());
            services.RemoveAll<IListingPhotoStorage>();
            services.AddSingleton<IListingPhotoStorage>(new PhotoFiles());
            services.RemoveAll<IMarketTransactionRunner>();
            services.AddSingleton<IMarketTransactionRunner>(new PassThroughTransactionRunner());
            services.RemoveAll<IPublisherPhoneLookup>();
            services.AddSingleton<IPublisherPhoneLookup>(new Phones());
            services.RemoveAll<IPhoneCodes>();
            services.AddSingleton<IPhoneCodes>(new Codes());
        }
    }

    /// <summary>Every account signs in with the number of the seeded profiles.</summary>
    private sealed class Phones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(PhoneNumber.Create("+963912345678"));
    }

    private sealed class Codes : IPhoneCodes
    {
        private int _sent;

        public Task<Result> SendAsync(string phone, CancellationToken cancellationToken = default) =>
            Task.FromResult(_sent++ == 0 ? Result.Success() : Result.Failure(PhoneAuthenticationErrors.TooManyRequests));

        public Task<Result> ConfirmAsync(string phone, string? code, CancellationToken cancellationToken = default) =>
            Task.FromResult(code == "123456" ? Result.Success() : Result.Failure(PhoneAuthenticationErrors.VerificationFailed));
    }

    private sealed class InMemoryContractorRepository : IContractorRepository, IContractorDirectoryQuery
    {
        public string? Words { get; private set; }

        public Task<ContractorDirectoryPage> ListAsync(string? governorate, ContractorSpecialty? specialty, IReadOnlyCollection<string> words, int skip, int take, CancellationToken cancellationToken = default)
        {
            Words = string.Join('|', words);
            Contractor[] found = [.. Items.Values
                .Where(c => c.IsPublished && (governorate is null || c.Governorate == governorate) && (specialty is null || c.Specialty == specialty))
                .Skip(skip)];
            return Task.FromResult(new ContractorDirectoryPage([.. found.Take(take).Select(c => new ContractorWithRating(c, 4.5, 2))], found.Length > take));
        }

        public Dictionary<Guid, Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(id));

        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.FirstOrDefault(c => c.OwnerUserId == ownerUserId));

        public Task<bool> TryAddAsync(Contractor contractor, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.FromResult(true);
        }

        public bool ChangedByAnotherRequest { get; set; }

        public Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>?>(!ChangedByAnotherRequest && Items.Remove(id) ? [] : null);
    }
}
