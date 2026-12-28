using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Listing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Tests;

public sealed class PublishListingEndpointTests
{
    private const string Issuer = "https://idp.example.test/";
    private const string Audience = "diyarak-api";

    private static readonly SymmetricSecurityKey SigningKey =
        new(
            Encoding.UTF8.GetBytes(
                "diyarak-api-tests-signing-key-32-bytes-minimum-2026"))
        {
            KeyId = "diyarak-api-tests",
        };

    [Fact]
    public async Task Publication_route_is_not_mapped_when_authentication_is_disabled()
    {
        using var factory = new TestApiFactory(
            userId: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Creation_route_is_not_mapped_when_authentication_is_disabled()
    {
        using var factory = new TestApiFactory(
            userId: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendCreateAsync(
            client,
            Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.PropertyListingAuthorizationChecker.CallCount);
        Assert.Null(factory.ListingRepository.AddedListing);
    }

    [Fact]
    public async Task Create_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendCreateAsync(
            client,
            Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(0, factory.PropertyListingAuthorizationChecker.CallCount);
        Assert.Null(factory.ListingRepository.AddedListing);
    }

    [Fact]
    public async Task Create_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "unmapped-user"));

        HttpResponseMessage response = await SendCreateAsync(
            client,
            Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(0, factory.PropertyListingAuthorizationChecker.CallCount);
        Assert.Null(factory.ListingRepository.AddedListing);
    }

    [Fact]
    public async Task Create_with_malformed_property_identifier_returns_400()
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendCreateAsync(
            client,
            "not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            CreateListingErrors.InvalidPropertyIdentifier.Code);
        Assert.Equal(0, factory.PropertyListingAuthorizationChecker.CallCount);
        Assert.Null(factory.ListingRepository.AddedListing);
    }

    [Fact]
    public async Task Create_with_missing_property_returns_409()
    {
        using var factory = new TestApiFactory(
            Guid.NewGuid(),
            listingCreationAuthorized: false);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendCreateAsync(
            client,
            Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            CreateListingErrors.PropertyNotFound.Code);
        Assert.Equal(1, factory.PropertyListingAuthorizationChecker.CallCount);
        Assert.Null(factory.ListingRepository.AddedListing);
    }

    [Theory]
    [InlineData("4b0f1a53-6f0e-4b0e-9a52-0d8f0c1c2d3e", HttpStatusCode.Created)]
    [InlineData("00000000-0000-0000-0000-000000000000", HttpStatusCode.BadRequest)]
    [InlineData("x", HttpStatusCode.BadRequest)]
    public async Task The_sender_may_choose_the_identifier(string listingId, HttpStatusCode expected)
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/listings", new { propertyId = Guid.NewGuid(), listingId });

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.Created ? Guid.Parse(listingId) : null, factory.ListingRepository.AddedListing?.Id);
    }

    [Fact]
    public async Task Create_with_mapped_user_returns_201_and_persists_owned_draft()
    {
        Guid userId = Guid.NewGuid();
        Guid propertyId = Guid.NewGuid();
        using var factory = new TestApiFactory(userId);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        Guid forgedPublisherUserId = Guid.NewGuid();
        Assert.NotEqual(userId, forgedPublisherUserId);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/market/listings",
            new
            {
                propertyId = propertyId.ToString(),
                publisherUserId = forgedPublisherUserId,
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, factory.PropertyListingAuthorizationChecker.CallCount);

        MarketListing listing = Assert.IsType<MarketListing>(
            factory.ListingRepository.AddedListing);

        Assert.Equal(userId, listing.PublisherUserId);
        Assert.Equal(propertyId, listing.SubjectReference.SubjectId);
        Assert.Equal(
            MarketListingSubjectTypes.Property,
            listing.SubjectReference.SubjectType);
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Null(factory.ListingRepository.SavedListing);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Guid responseListingId =
            document.RootElement
                .GetProperty("listingId")
                .GetGuid();

        Assert.Equal(listing.Id, responseListingId);
        Assert.Equal(
            listing.Version,
            document.RootElement.GetProperty("version").GetInt64());
        Assert.Equal(
            $"/api/market/listings/{listing.Id}",
            response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Management_collection_route_is_not_mapped_when_authentication_is_disabled()
    {
        using var factory = new TestApiFactory(
            userId: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendListAsync(client);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            0,
            factory.ListingRepository.FindByPublisherCallCount);
    }

    [Fact]
    public async Task List_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendListAsync(client);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(
            0,
            factory.ListingRepository.FindByPublisherCallCount);
    }

    [Fact]
    public async Task List_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "unmapped-user"));

        HttpResponseMessage response = await SendListAsync(client);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            0,
            factory.ListingRepository.FindByPublisherCallCount);
    }

    [Fact]
    public async Task List_with_mapped_user_returns_empty_array_when_no_listing_exists()
    {
        Guid userId = Guid.NewGuid();
        using var factory = new TestApiFactory(userId);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendListAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            1,
            factory.ListingRepository.FindByPublisherCallCount);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;
        Assert.Equal(0, root.GetProperty("items").GetArrayLength());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(20, root.GetProperty("pageSize").GetInt32());
        Assert.False(root.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task List_with_mapped_non_owner_does_not_expose_listing()
    {
        MarketListing listing = CreateReadyListing();
        Guid otherUserId = Guid.NewGuid();
        Assert.NotEqual(
            listing.PublisherUserId,
            otherUserId);

        using var factory = new TestApiFactory(
            otherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendListAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Assert.Equal(
            0,
            document.RootElement
                .GetProperty("items")
                .GetArrayLength());
    }

    [Fact]
    public async Task List_with_invalid_pagination_returns_400()
    {
        Guid userId = Guid.NewGuid();
        using var factory = new TestApiFactory(userId);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync("/api/market/listings?page=0&pageSize=20");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            ListOwnedListingsErrors.InvalidPagination.Code);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(0, factory.ListingRepository.FindByPublisherCallCount);
    }

    [Fact]
    public async Task List_says_where_each_property_of_the_owner_is_and_how_large()
    {
        MarketListing own = CreateReadyListing();
        MarketListing other = CreateReadyListing(own.PublisherUserId);
        using var factory = new TestApiFactory(own.PublisherUserId, own);
        factory.ListingRepository.AdditionalListings.Add(other);
        factory.Properties.Owners[own.SubjectReference.SubjectId] = own.PublisherUserId;
        factory.Properties.Owners[other.SubjectReference.SubjectId] = Guid.NewGuid();
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        using JsonDocument page = JsonDocument.Parse(await client.GetStringAsync("/api/market/listings"));

        var items = page.RootElement.GetProperty("items").EnumerateArray().ToDictionary(item => item.GetProperty("listingId").GetGuid());
        JsonElement property = items[own.Id].GetProperty("property");
        Assert.Equal("Damascus", property.GetProperty("address").GetProperty("governorate").GetString());
        Assert.Equal("المزة", property.GetProperty("address").GetProperty("district").GetString());
        Assert.Equal(120, property.GetProperty("livingArea").GetProperty("value").GetDecimal());
        Assert.False(items[other.Id].TryGetProperty("property", out _));
    }

    [Theory]
    [InlineData("status=Sold")]
    [InlineData("status=1")]
    [InlineData("status=Draft&status=Closed")]
    [InlineData("q=a&q=b")]
    public async Task List_with_invalid_filter_returns_400(string query)
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await client.GetAsync($"/api/market/listings?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(response, ListOwnedListingsErrors.InvalidFilter.Code);
    }

    [Fact]
    public async Task List_filters_by_status_and_text_and_keeps_them_in_the_links()
    {
        MarketListing first = CreateReadyListing();
        using var factory = new TestApiFactory(first.PublisherUserId, first);
        factory.ListingRepository.AdditionalListings.Add(CreateReadyListing(first.PublisherUserId));
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage drafts = await client.GetAsync($"/api/market/listings?status=draft&q={Uri.EscapeDataString(first.Headline!.Value)}&pageSize=1");
        using JsonDocument found = JsonDocument.Parse(await drafts.Content.ReadAsStringAsync());
        using JsonDocument closed = JsonDocument.Parse(await client.GetStringAsync("/api/market/listings?status=Closed"));

        Assert.Equal(2, found.RootElement.GetProperty("total").GetInt32());
        Assert.Contains("?status=draft&q=", drafts.Headers.GetValues("Link").Single());
        Assert.Equal(0, closed.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(2, closed.RootElement.GetProperty("statusCounts").GetProperty("Draft").GetInt32());
    }

    [Fact]
    public async Task List_first_page_with_more_results_exposes_next_link()
    {
        MarketListing first = CreateReadyListing();
        MarketListing second = CreateReadyListing(first.PublisherUserId);

        using var factory = new TestApiFactory(
            first.PublisherUserId,
            first);
        factory.ListingRepository.AdditionalListings.Add(second);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync(
                "/api/market/listings?page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "</api/market/listings?page=2&pageSize=1>; rel=\"next\"",
            response.Headers.GetValues("Link").Single());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task List_middle_page_exposes_prev_and_next_links()
    {
        MarketListing first = CreateReadyListing();
        MarketListing second = CreateReadyListing(first.PublisherUserId);
        MarketListing third = CreateReadyListing(first.PublisherUserId);

        using var factory = new TestApiFactory(
            first.PublisherUserId,
            first);
        factory.ListingRepository.AdditionalListings.Add(second);
        factory.ListingRepository.AdditionalListings.Add(third);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync(
                "/api/market/listings?page=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "</api/market/listings?page=1&pageSize=1>; rel=\"prev\", " +
            "</api/market/listings?page=3&pageSize=1>; rel=\"next\"",
            response.Headers.GetValues("Link").Single());
    }

    [Fact]
    public async Task List_last_page_exposes_prev_link_only()
    {
        MarketListing first = CreateReadyListing();
        MarketListing second = CreateReadyListing(first.PublisherUserId);

        using var factory = new TestApiFactory(
            first.PublisherUserId,
            first);
        factory.ListingRepository.AdditionalListings.Add(second);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync(
                "/api/market/listings?page=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "</api/market/listings?page=1&pageSize=1>; rel=\"prev\"",
            response.Headers.GetValues("Link").Single());
    }

    [Fact]
    public async Task List_with_mapped_owner_returns_management_representation()
    {
        MarketListing listing = CreateReadyListing();
        listing.SetAvailableFromDate(
            new ListingAvailableFromDate(
                new DateOnly(2026, 10, 1)));

        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendListAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(
            1,
            factory.ListingRepository.FindByPublisherCallCount);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;
        Assert.Equal(1, root.GetProperty("items").GetArrayLength());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(20, root.GetProperty("pageSize").GetInt32());
        Assert.False(root.GetProperty("hasMore").GetBoolean());

        JsonElement item = root.GetProperty("items")[0];
        Assert.Equal(
            listing.Id,
            item.GetProperty("listingId").GetGuid());
        Assert.Equal(
            listing.Version,
            item.GetProperty("version").GetInt64());
        Assert.Equal(
            ListingStatus.Draft.ToString(),
            item.GetProperty("status").GetString());
        Assert.Equal(
            listing.SubjectReference.SubjectId,
            item.GetProperty("subject")
                .GetProperty("subjectId")
                .GetGuid());
        Assert.Equal(
            "Property for sale",
            item.GetProperty("headline").GetString());
        Assert.Equal(
            "2026-10-01",
            item.GetProperty("availableFromDate").GetString());
        Assert.False(
            item.TryGetProperty(
                "publisherUserId",
                out _));
    }

    [Fact]
    public async Task Direct_loading_route_is_not_mapped_when_authentication_is_disabled()
    {
        using var factory = new TestApiFactory(
            userId: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "unmapped-user"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_with_malformed_listing_identifier_returns_400()
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await client.GetAsync(
            "/api/market/listings/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            GetListingErrors.InvalidIdentifier.Code);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_missing_listing_returns_404()
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            GetListingErrors.NotFound.Code);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_with_mapped_non_owner_returns_concealed_404()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            Guid.NewGuid(),
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-non-owner"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            GetListingErrors.NotFound.Code);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_with_mapped_owner_returns_current_listing_state()
    {
        MarketListing listing = CreateReadyListing();
        listing.SetAvailableFromDate(
            new ListingAvailableFromDate(
                new DateOnly(2026, 10, 1)));
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;

        Assert.Equal(
            listing.Id,
            root.GetProperty("listingId").GetGuid());
        Assert.Equal(
            listing.Version,
            root.GetProperty("version").GetInt64());
        Assert.Equal(
            "Draft",
            root.GetProperty("status").GetString());
        Assert.Equal(
            listing.SubjectReference.SubjectId,
            root.GetProperty("subject")
                .GetProperty("subjectId")
                .GetGuid());
        Assert.Equal(
            MarketListingSubjectTypes.Property,
            root.GetProperty("subject")
                .GetProperty("subjectType")
                .GetString());
        Assert.Equal(
            "Owner",
            root.GetProperty("context")
                .GetProperty("publishingRole")
                .GetString());
        Assert.Equal(
            "Sell",
            root.GetProperty("context")
                .GetProperty("transactionIntent")
                .GetString());
        Assert.Equal(
            "Property for sale",
            root.GetProperty("headline").GetString());
        Assert.True(
            root.GetProperty("price")
                .GetProperty("isOnRequest")
                .GetBoolean());
        Assert.Equal(
            "2026-10-01",
            root.GetProperty("availableFromDate").GetString());
        Assert.False(
            root.TryGetProperty("publisherUserId", out _));
    }

    [Fact]
    public async Task Get_with_mapped_owner_can_load_published_listing()
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Assert.Equal(
            "Published",
            document.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Publish_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_invalid_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                JwtBearerDefaults.AuthenticationScheme,
                "not-a-jwt");

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_wrong_signature_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        var untrustedKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                "untrusted-tests-signing-key-32-bytes-minimum-2026"))
        {
            KeyId = "untrusted-tests",
        };

        AddBearerToken(
            client,
            CreateToken(
                subject: "external-user",
                signingKey: untrustedKey));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_untrusted_issuer_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(
                subject: "external-user",
                issuer: "https://untrusted.example.test/"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_wrong_audience_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(
                subject: "external-user",
                audience: "some-other-api"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_expired_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(
                subject: "external-user",
                expires: DateTime.UtcNow.AddMinutes(-2)));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_id_token_shape_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(
                subject: "external-user",
                tokenType: "JWT"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "unmapped-user"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_mapped_non_owner_returns_concealed_404()
    {
        MarketListing listing = CreateReadyListing();
        Guid nonOwnerUserId = Guid.NewGuid();
        Assert.NotEqual(listing.PublisherUserId, nonOwnerUserId);

        using var factory = new TestApiFactory(
            nonOwnerUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-non-owner"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            PublishListingErrors.NotFound.Code);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
        Assert.Equal(0, factory.PropertyChecker.CallCount);
        Assert.Null(factory.ListingRepository.SavedListing);
    }

    [Fact]
    public async Task Publish_with_mapped_user_and_missing_listing_returns_same_404_code()
    {
        using var factory = new TestApiFactory(
            Guid.NewGuid(),
            listing: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            PublishListingErrors.NotFound.Code);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
        Assert.Equal(0, factory.PropertyChecker.CallCount);
    }

    [Fact]
    public async Task Publish_with_malformed_listing_identifier_returns_400()
    {
        Guid userId = Guid.NewGuid();
        using var factory = new TestApiFactory(userId);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-user"));

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/market/listings/not-a-guid/publish");
        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            PublishListingErrors.InvalidIdentifier.Code);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Publish_with_missing_property_returns_409()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing,
            propertyExists: false);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            PublishListingErrors.PropertyNotFound.Code);
        Assert.Equal(1, factory.PropertyChecker.CallCount);
        Assert.Null(factory.ListingRepository.SavedListing);
    }

    [Fact]
    public async Task Publish_with_concurrent_modification_returns_409()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        factory.ListingRepository.SaveAccepted = false;
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            PublishListingErrors.ConcurrentModification.Code);
        Assert.Equal(
            listing.Version,
            factory.ListingRepository.LastExpectedVersion);
        Assert.Equal(1, factory.PropertyChecker.CallCount);
    }

    [Fact]
    public async Task Publish_with_mapped_owner_returns_204_and_persists_publication()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Same(
            listing,
            factory.ListingRepository.SavedListing);
        Assert.Equal(
            listing.Version,
            factory.ListingRepository.LastExpectedVersion);
        Assert.Equal(1, factory.PropertyChecker.CallCount);
    }

    [Theory]
    [InlineData("All", true, HttpStatusCode.Accepted, ListingStatus.PendingReview)]
    [InlineData("NewPublishers", false, HttpStatusCode.Accepted, ListingStatus.PendingReview)]
    [InlineData("NewPublishers", true, HttpStatusCode.NoContent, ListingStatus.Published)]
    [InlineData("Off", false, HttpStatusCode.NoContent, ListingStatus.Published)]
    public async Task Publish_sends_drafts_for_review_as_configured(
        string mode,
        bool publishedBefore,
        HttpStatusCode expectedStatusCode,
        ListingStatus expectedStatus)
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing,
            reviewBeforePublication: mode);
        factory.PublicationHistory.HasPublished = publishedBefore;
        using HttpClient client = factory.CreateClient();

        AddBearerToken(
            client,
            CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendPublishAsync(
            client,
            listing.Id);

        Assert.Equal(expectedStatusCode, response.StatusCode);
        Assert.Equal(expectedStatus, listing.Status);
        Assert.Equal(expectedStatus == ListingStatus.Published, listing.PublishedAt is not null);
        Assert.Equal(expectedStatus == ListingStatus.PendingReview, listing.ReviewRequestedAt is not null);
        Assert.Same(listing, factory.ListingRepository.SavedListing);
    }

    [Theory]
    [InlineData("Off", false, false)]
    [InlineData("NewPublishers", false, true)]
    [InlineData("NewPublishers", true, false)]
    [InlineData("All", true, true)]
    public async Task Publishers_can_check_whether_publishing_waits_for_review(
        string mode,
        bool publishedBefore,
        bool expected)
    {
        using var factory = new TestApiFactory(
            Guid.NewGuid(),
            reviewBeforePublication: mode);
        factory.PublicationHistory.HasPublished = publishedBefore;
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/review-before-publication");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expected, body.RootElement.GetProperty("required").GetBoolean());
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Checking_review_before_publication_requires_signing_in()
    {
        using var factory = new TestApiFactory(Guid.NewGuid(), reviewBeforePublication: "All");
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/review-before-publication");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Owner_can_withdraw_a_listing_from_review_back_to_draft()
    {
        MarketListing listing = CreateReadyListing();
        listing.SubmitForReview(DateTimeOffset.UnixEpoch);
        using var factory = new TestApiFactory(listing.PublisherUserId, listing);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage withdrawn = await client.PostAsync($"/api/market/listings/{listing.Id}/withdraw", null);

        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Null(listing.ReviewRequestedAt);
        using (JsonDocument body = JsonDocument.Parse(await withdrawn.Content.ReadAsStringAsync()))
            Assert.Equal(listing.Version + 1, body.RootElement.GetProperty("version").GetInt64());

        HttpResponseMessage again = await client.PostAsync($"/api/market/listings/{listing.Id}/withdraw", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        await AssertProblemCodeAsync(again, ChangeListingStatusErrors.InvalidTransition.Code);
    }

    [Fact]
    public async Task Owner_can_confirm_a_published_listing_is_still_available()
    {
        var publishedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        MarketListing listing = CreateReadyListing();
        listing.Publish(publishedAt);
        using var factory = new TestApiFactory(listing.PublisherUserId, listing);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage confirmed = await client.PostAsync($"/api/market/listings/{listing.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.True(listing.ConfirmedAt > publishedAt);
        using (JsonDocument body = JsonDocument.Parse(await confirmed.Content.ReadAsStringAsync()))
            Assert.Equal(listing.Version + 1, body.RootElement.GetProperty("version").GetInt64());

        // A paused listing is confirmed by resuming it.
        listing.Pause();
        HttpResponseMessage paused = await client.PostAsync($"/api/market/listings/{listing.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, paused.StatusCode);
        await AssertProblemCodeAsync(paused, ChangeListingStatusErrors.InvalidTransition.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(30)]
    public async Task Owner_sees_when_a_listing_was_confirmed_and_the_time_to_confirm_it_by_while_expiry_is_on(int? afterDays)
    {
        DateTimeOffset publishedAt = DateTimeOffset.UtcNow.AddDays(-2);
        MarketListing listing = CreateReadyListing();
        listing.Publish(publishedAt);
        using var factory = new TestApiFactory(listing.PublisherUserId, listing, listingExpiryAfterDays: afterDays);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync($"/api/market/listings/{listing.Id}"));

        Assert.Equal(publishedAt, body.RootElement.GetProperty("confirmedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("expiredAt").ValueKind);
        JsonElement confirmBy = body.RootElement.GetProperty("confirmBy");
        if (afterDays is { } days)
            Assert.Equal(publishedAt.AddDays(days), confirmBy.GetDateTimeOffset());
        else
            Assert.Equal(JsonValueKind.Null, confirmBy.ValueKind);
    }

    [Fact]
    public async Task A_featured_listing_has_the_period_after_its_featuring_ends_to_be_confirmed_in()
    {
        DateTimeOffset publishedAt = DateTimeOffset.UtcNow.AddDays(-2);
        DateTimeOffset featuredUntil = publishedAt.AddDays(20);
        MarketListing listing = CreateReadyListing();
        listing.Publish(publishedAt);
        using var factory = new TestApiFactory(listing.PublisherUserId, listing, listingExpiryAfterDays: 30);
        factory.StaleListings.FeaturedUntil[listing.Id] = featuredUntil;
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync($"/api/market/listings/{listing.Id}"));

        Assert.Equal(featuredUntil.AddDays(30), body.RootElement.GetProperty("confirmBy").GetDateTimeOffset());
    }

    [Fact]
    public async Task A_listing_whose_publisher_was_asked_has_at_least_a_week_from_the_request_to_be_confirmed_in()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset requestedAt = now.AddDays(-2);
        MarketListing listing = CreateReadyListing();
        listing.Publish(now.AddDays(-29));
        listing.RequestConfirmation(requestedAt);
        using var factory = new TestApiFactory(listing.PublisherUserId, listing, listingExpiryAfterDays: 30);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync($"/api/market/listings/{listing.Id}"));

        Assert.Equal(requestedAt.AddDays(7), body.RootElement.GetProperty("confirmBy").GetDateTimeOffset());
    }

    [Fact]
    public async Task Owner_sees_when_an_expired_listing_was_paused()
    {
        var publishedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset expiredAt = publishedAt.AddDays(31);
        MarketListing listing = CreateReadyListing();
        listing.Publish(publishedAt);
        listing.Expire(expiredAt);
        using var factory = new TestApiFactory(listing.PublisherUserId, listing, listingExpiryAfterDays: 30);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/listings"));

        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Paused", item.GetProperty("status").GetString());
        Assert.Equal(expiredAt, item.GetProperty("expiredAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("confirmBy").ValueKind);
    }

    [Fact]
    public void An_unknown_review_mode_stops_the_api_at_startup()
    {
        using var factory = new TestApiFactory(Guid.NewGuid(), reviewBeforePublication: "1");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Moderation:ReviewBeforePublication", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            Guid.NewGuid(),
            """{"version":1,"headline":"Updated"}""");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Update_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "unmapped-user"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            Guid.NewGuid(),
            """{"version":1,"headline":"Updated"}""");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Update_with_mapped_non_owner_returns_concealed_404()
    {
        MarketListing listing = CreateReadyListing();
        Guid nonOwnerUserId = Guid.NewGuid();
        using var factory = new TestApiFactory(nonOwnerUserId, listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-non-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$"""{"version":{{listing.Version}},"headline":"Updated"}""");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(response, UpdateListingErrors.NotFound.Code);
        Assert.Null(factory.ListingRepository.SavedListing);
    }

    [Fact]
    public async Task Update_with_invalid_patch_returns_400()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            """{"headline":"Updated"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            UpdateListingErrors.InvalidPatch.Code);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Update_with_stale_version_returns_409()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$"""{"version":{{listing.Version + 1}},"headline":"Updated"}""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            UpdateListingErrors.ConcurrentModification.Code);
        Assert.Null(factory.ListingRepository.SavedListing);
    }

    [Fact]
    public async Task Update_closed_listing_returns_409()
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        listing.Close(ListingClosureReason.Sold);
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$"""{"version":{{listing.Version}},"headline":"Updated"}""");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertProblemCodeAsync(response, UpdateListingErrors.CannotEdit.Code);
        Assert.Null(factory.ListingRepository.SavedListing);
    }

    [Fact]
    public async Task Update_with_mapped_owner_applies_partial_patch_and_returns_next_version()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$"""{"version":{{listing.Version}},"headline":"Updated headline"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Updated headline", listing.Headline!.Value);
        Assert.Same(listing, factory.ListingRepository.SavedListing);
        Assert.Equal(
            listing.Version,
            factory.ListingRepository.LastExpectedVersion);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Assert.Equal(listing.Id, document.RootElement.GetProperty("listingId").GetGuid());
        Assert.Equal(
            listing.Version + 1,
            document.RootElement.GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task Update_can_replace_context_and_known_price()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$$"""{"version":{{{listing.Version}}},"context":{"publishingRole":"ProfessionalOrAgent","transactionIntent":"Sell"},"price":{"isOnRequest":false,"amount":250000,"currency":"EUR"}}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            PublishingRole.ProfessionalOrAgent,
            listing.Context!.PublishingRole);
        Assert.Equal(TransactionIntent.Sell, listing.Context.TransactionIntent);
        Assert.False(listing.Price!.IsOnRequest);
        Assert.Equal(250_000m, listing.Price.Amount!.Value.Amount);
        Assert.Equal("EUR", listing.Price.Amount.Value.Currency.Code);
    }

    [Fact]
    public async Task Update_with_version_only_returns_400_no_changes()
    {
        MarketListing listing = CreateReadyListing();
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$"""{"version":{{listing.Version}}}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(response, UpdateListingErrors.NoChanges.Code);
        Assert.Null(factory.ListingRepository.SavedListing);
    }

    [Fact]
    public async Task Update_can_clear_available_from_date_with_explicit_null()
    {
        MarketListing listing = CreateReadyListing();
        listing.SetAvailableFromDate(
            new ListingAvailableFromDate(new DateOnly(2026, 10, 1)));
        using var factory = new TestApiFactory(
            listing.PublisherUserId,
            listing);
        using HttpClient client = factory.CreateClient();

        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await SendUpdateAsync(
            client,
            listing.Id,
            $$"""{"version":{{listing.Version}},"availableFromDate":null}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(listing.AvailableFromDate);
    }

    private static Task<HttpResponseMessage> SendCreateAsync(
        HttpClient client,
        string propertyId) =>
        client.PostAsJsonAsync(
            "/api/market/listings",
            new
            {
                propertyId,
            });

    private static Task<HttpResponseMessage> SendListAsync(
        HttpClient client) =>
        client.GetAsync("/api/market/listings");

    private static Task<HttpResponseMessage> SendGetAsync(
        HttpClient client,
        Guid listingId) =>
        client.GetAsync(
            $"/api/market/listings/{listingId}");

    private static async Task<HttpResponseMessage> SendUpdateAsync(
        HttpClient client,
        Guid listingId,
        string json)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Patch,
            $"/api/market/listings/{listingId}")
        {
            Content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"),
        };

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Owner_can_pause_resume_and_close_published_listing()
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        using var factory = new TestApiFactory(listing.PublisherUserId, listing);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage paused = await client.PostAsync($"/api/market/listings/{listing.Id}/pause", null);
        Assert.Equal(HttpStatusCode.OK, paused.StatusCode);
        Assert.Equal(ListingStatus.Paused, listing.Status);
        using (JsonDocument body = JsonDocument.Parse(await paused.Content.ReadAsStringAsync()))
            Assert.Equal(listing.Version + 1, body.RootElement.GetProperty("version").GetInt64());

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/market/listings/{listing.Id}/resume", null)).StatusCode);
        Assert.Equal(ListingStatus.Published, listing.Status);

        HttpResponseMessage closed = await client.PostAsync(
            $"/api/market/listings/{listing.Id}/close",
            new StringContent("""{"reason":"Sold"}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal(ListingStatus.Closed, listing.Status);
        Assert.Equal(ListingClosureReason.Sold, listing.ClosureReason);

        HttpResponseMessage again = await client.PostAsync($"/api/market/listings/{listing.Id}/pause", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        await AssertProblemCodeAsync(again, ChangeListingStatusErrors.InvalidTransition.Code);
    }

    [Fact]
    public async Task Owner_can_delete_draft_with_matching_version()
    {
        MarketListing draft = CreateReadyListing();
        using var factory = new TestApiFactory(draft.PublisherUserId, draft);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/listings/{draft.Id}?version={draft.Version}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(draft.Id, factory.DeletionStore.DeletedListingId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?version=0")]
    [InlineData("?version=abc")]
    public async Task Delete_requires_a_positive_version(string query)
    {
        MarketListing draft = CreateReadyListing();
        using var factory = new TestApiFactory(draft.PublisherUserId, draft);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/listings/{draft.Id}{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(factory.DeletionStore.DeletedListingId);
    }

    [Fact]
    public async Task Delete_of_published_listing_returns_409_and_non_owner_gets_404()
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        using var owner = new TestApiFactory(listing.PublisherUserId, listing);
        using HttpClient ownerClient = owner.CreateClient();
        AddBearerToken(ownerClient, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage published = await ownerClient.DeleteAsync($"/api/market/listings/{listing.Id}?version={listing.Version}");
        Assert.Equal(HttpStatusCode.Conflict, published.StatusCode);
        await AssertProblemCodeAsync(published, DeleteDraftListingErrors.NotDraft.Code);

        MarketListing draft = CreateReadyListing();
        using var stranger = new TestApiFactory(Guid.NewGuid(), draft);
        using HttpClient strangerClient = stranger.CreateClient();
        AddBearerToken(strangerClient, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage foreign = await strangerClient.DeleteAsync($"/api/market/listings/{draft.Id}?version={draft.Version}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Null(stranger.DeletionStore.DeletedListingId);
    }

    [Fact]
    public async Task Favorites_can_be_saved_checked_listed_and_removed()
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        using var factory = new TestApiFactory(Guid.NewGuid(), listing);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/api/market/favorites/{listing.Id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/api/market/favorites/{listing.Id}", null)).StatusCode);
        Assert.Single(factory.FavoriteStore.Items);

        using (JsonDocument status = JsonDocument.Parse(await client.GetStringAsync($"/api/market/favorites/{listing.Id}")))
            Assert.True(status.RootElement.GetProperty("isFavorite").GetBoolean());

        HttpResponseMessage page = await client.GetAsync("/api/market/favorites?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("no-store", page.Headers.CacheControl?.ToString());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/market/favorites/{listing.Id}")).StatusCode);
        Assert.Empty(factory.FavoriteStore.Items);
    }

    [Fact]
    public async Task Drafts_cannot_be_saved_and_bad_input_returns_400()
    {
        MarketListing draft = CreateReadyListing();
        using var factory = new TestApiFactory(Guid.NewGuid(), draft);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage hidden = await client.PutAsync($"/api/market/favorites/{draft.Id}", null);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        await AssertProblemCodeAsync(hidden, "market.favorite.listing_not_found");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync("/api/market/favorites/not-a-guid", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/market/favorites?pageSize=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/market/favorites?page=abc")).StatusCode);
        Assert.Empty(factory.FavoriteStore.Items);
    }

    [Fact]
    public async Task Favorites_require_authentication()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/favorites")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsync($"/api/market/favorites/{Guid.NewGuid()}", null)).StatusCode);
    }

    [Fact]
    public async Task Delete_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/listings/{Guid.NewGuid()}?version=1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"reason":"Destroyed"}""")]
    [InlineData("""{"reason":"sold"}""")]
    [InlineData("""{}""")]
    public async Task Close_requires_a_valid_reason(string body)
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        using var factory = new TestApiFactory(listing.PublisherUserId, listing);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await client.PostAsync(
            $"/api/market/listings/{listing.Id}/close",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ListingStatus.Published, listing.Status);
    }

    [Fact]
    public async Task Status_change_by_non_owner_returns_concealed_404()
    {
        MarketListing listing = CreateReadyListing();
        listing.Publish();
        using var factory = new TestApiFactory(Guid.NewGuid(), listing);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken(subject: "mapped-owner"));

        HttpResponseMessage response = await client.PostAsync($"/api/market/listings/{listing.Id}/pause", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ListingStatus.Published, listing.Status);
    }

    private static async Task<HttpResponseMessage> SendPublishAsync(
        HttpClient client,
        Guid listingId)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/market/listings/{listingId}/publish");

        return await client.SendAsync(request);
    }

    private static void AddBearerToken(
        HttpClient client,
        string token)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                JwtBearerDefaults.AuthenticationScheme,
                token);
    }

    private static string CreateToken(
        string subject,
        string issuer = Issuer,
        string audience = Audience,
        string tokenType = "at+jwt",
        SecurityKey? signingKey = null,
        DateTime? expires = null)
    {
        DateTime now = DateTime.UtcNow;
        var credentials = new SigningCredentials(
            signingKey ?? SigningKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims:
            [
                new Claim("sub", subject),
            ],
            notBefore: now.AddMinutes(-10),
            expires: expires ?? now.AddMinutes(5),
            signingCredentials: credentials);

        token.Header["typ"] = tokenType;

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task AssertProblemCodeAsync(
        HttpResponseMessage response,
        string expectedCode)
    {
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;

        Assert.Equal(
            expectedCode,
            root.GetProperty("code").GetString());
        Assert.False(
            string.IsNullOrWhiteSpace(
                root.GetProperty("traceId").GetString()));
    }

    private static MarketListing CreateReadyListing(
        Guid? publisherUserId = null)
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            publisherUserId ?? Guid.NewGuid(),
            new ListingSubjectReference(
                Guid.NewGuid(),
                MarketListingSubjectTypes.Property));

        listing.SetContext(
            new ListingContext(
                PublishingRole.Owner,
                TransactionIntent.Sell));
        listing.SetHeadline(
            new ListingHeadline("Property for sale"));
        listing.SetPrice(ListingPrice.OnRequest());

        return listing;
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly Guid? _userId;

        private readonly bool _authenticationEnabled;

        private readonly string? _reviewBeforePublication;

        private readonly int? _listingExpiryAfterDays;

        public TestApiFactory(
            Guid? userId,
            MarketListing? listing = null,
            bool propertyExists = true,
            bool listingCreationAuthorized = true,
            bool authenticationEnabled = true,
            string? reviewBeforePublication = null,
            int? listingExpiryAfterDays = null)
        {
            _userId = userId;
            _authenticationEnabled = authenticationEnabled;
            _reviewBeforePublication = reviewBeforePublication;
            _listingExpiryAfterDays = listingExpiryAfterDays;
            ListingRepository =
                new StubMarketListingRepository(listing);
            PropertyChecker =
                new StubPropertyExistenceChecker(propertyExists);
            PropertyListingAuthorizationChecker =
                new StubPropertyListingAuthorizationChecker(
                    listingCreationAuthorized);
        }

        public StubMarketListingRepository ListingRepository { get; }

        public StubDraftListingDeletionStore DeletionStore { get; } = new();

        public StubListingFavoriteStore FavoriteStore { get; } = new();

        public StubPropertyExistenceChecker PropertyChecker { get; }

        public OwnedProperties Properties { get; } = new();

        public StubPublicationHistory PublicationHistory { get; } = new();

        public StubStaleListingQuery StaleListings { get; } = new();

        public StubPropertyListingAuthorizationChecker
            PropertyListingAuthorizationChecker
        { get; }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(
                configuration =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Postgres"] =
                                "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                            ["Authentication:Enabled"] =
                                _authenticationEnabled.ToString(),
                            ["Authentication:Issuer"] = Issuer,
                            ["Authentication:Audience"] = Audience,
                            ["Authentication:RequireHttpsMetadata"] = "true",
                            ["Cors:AllowedOrigins:0"] =
                                "http://localhost:5173",
                            ["Moderation:ReviewBeforePublication"] = _reviewBeforePublication,
                        });

                    if (_listingExpiryAfterDays is { } afterDays)
                    {
                        configuration.AddInMemoryCollection(
                            new Dictionary<string, string?>
                            {
                                ["ListingExpiry:Enabled"] = "true",
                                ["OwnerNotices:Enabled"] = "true",
                                ["OwnerNotices:PortalUrl"] = "https://diyarak.app",
                                ["ListingExpiry:AfterDays"] = afterDays.ToString(CultureInfo.InvariantCulture),
                            });
                    }
                });

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.ConfigureServices(
                services =>
                {
                    TestApiFactoryBase.RegisterDefaultStubs(services);

                    services.RemoveAll<IExternalIdentityResolver>();
                    services.AddSingleton<IExternalIdentityResolver>(
                        new StubExternalIdentityResolver(_userId));
                    services.RemoveAll<IMarketListingRepository>();
                    services.AddSingleton<IMarketListingRepository>(
                        ListingRepository);
                    services.RemoveAll<IMarketPropertyRepository>();
                    services.AddSingleton<IMarketPropertyRepository>(Properties);
                    services.RemoveAll<IPropertyExistenceChecker>();
                    services.AddSingleton<IPropertyExistenceChecker>(
                        PropertyChecker);
                    services.RemoveAll<
                        IPropertyListingAuthorizationChecker>();
                    services.AddSingleton<
                        IPropertyListingAuthorizationChecker>(
                        PropertyListingAuthorizationChecker);
                    services.RemoveAll<IMarketTransactionRunner>();
                    services.AddSingleton<IMarketTransactionRunner>(
                        new StubMarketTransactionRunner());
                    services.RemoveAll<IListingFavoriteStore>();
                    services.AddSingleton<IListingFavoriteStore>(FavoriteStore);
                    services.RemoveAll<IDraftListingDeletionStore>();
                    services.AddSingleton<IDraftListingDeletionStore>(DeletionStore);
                    services.RemoveAll<IListingPhotoStorage>();
                    services.AddSingleton<IListingPhotoStorage>(new NoOpPhotoStorage());
                    services.RemoveAll<Diyarak.Market.Application.Moderation.IPublicationHistory>();
                    services.AddSingleton<Diyarak.Market.Application.Moderation.IPublicationHistory>(PublicationHistory);
                    services.RemoveAll<IStaleListingQuery>();
                    services.AddSingleton<IStaleListingQuery>(StaleListings);

                    services.PostConfigure<JwtBearerOptions>(
                        JwtBearerDefaults.AuthenticationScheme,
                        options =>
                        {
                            var configuration =
                                new OpenIdConnectConfiguration
                                {
                                    Issuer = Issuer,
                                };

                            configuration.SigningKeys.Add(SigningKey);
                            options.Configuration = configuration;
                            options.ConfigurationManager =
                                new StaticConfigurationManager<
                                    OpenIdConnectConfiguration>(
                                    configuration);
                        });
                });
        }
    }

    private sealed class StubMarketTransactionRunner
        : IMarketTransactionRunner
    {
        public async Task<Result> ExecuteAsync(
            Func<CancellationToken, Task<Result>> operation,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(operation);

            return await operation(cancellationToken);
        }

        public async Task<Result<T>> ExecuteAsync<T>(
            Func<CancellationToken, Task<Result<T>>> operation,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(operation);

            return await operation(cancellationToken);
        }
    }

    private sealed class StubExternalIdentityResolver(
        Guid? userId)
        : IExternalIdentityResolver
    {
        public Task<Guid?> ResolveUserIdAsync(
            ExternalIdentity identity,
            Guid? sessionId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(userId);
    }

    public sealed class StubListingFavoriteStore : Diyarak.Market.Application.Favorites.IListingFavoriteStore
    {
        public Task<IReadOnlyList<Diyarak.Market.Application.Favorites.FavoritePriceChange>> ListPriceChangesAsync(Guid userId, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Favorites.FavoritePriceChange>>([]);

        public HashSet<(Guid UserId, Guid ListingId)> Items { get; } = [];

        public Task<bool> AddAsync(Guid userId, Guid listingId, Diyarak.Market.Listing.ListingPrice? price, DateTimeOffset savedAt, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Add((userId, listingId)));

        public Task RemoveAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default)
        {
            Items.Remove((userId, listingId));
            return Task.CompletedTask;
        }

        public Task<int> CountPublishedAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(item => item.UserId == userId));

        public Task<bool> ContainsAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Contains((userId, listingId)));

        public Task<int> CountForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(item => item.ListingId == listingId));

        public Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(Guid userId, int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedListingProjection>>([]);

        public Task<IReadOnlyList<Diyarak.Market.Application.Favorites.EndedFavorite>> ListEndedAsync(Guid userId, DateTimeOffset closedAfter, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Favorites.EndedFavorite>>([]);
    }

    public sealed class StubDraftListingDeletionStore : IDraftListingDeletionStore
    {
        public Guid? DeletedListingId { get; private set; }

        public Task<bool> TryDeleteListingAsync(Guid listingId, long expectedVersion, CancellationToken cancellationToken = default)
        {
            DeletedListingId = listingId;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<string>> DeletePhotosAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task DeletePropertyIfUnreferencedAsync(Guid propertyId, Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class NoOpPhotoStorage : Diyarak.Market.Application.Photos.IListingPhotoStorage
    {
        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    public sealed class StubMarketListingRepository(
        MarketListing? listing)
        : IMarketListingRepository
    {
        public int FindCallCount { get; private set; }

        public MarketListing? SavedListing { get; private set; }

        public Task<MarketListing?> FindByIdAsync(
            Guid listingId,
            CancellationToken cancellationToken = default)
        {
            FindCallCount++;

            MarketListing? result =
                listing?.Id == listingId
                    ? listing
                    : null;

            return Task.FromResult(result);
        }

        public int FindByPublisherCallCount { get; private set; }

        public List<MarketListing> AdditionalListings { get; } = [];

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(
            Guid publisherUserId,
            CancellationToken cancellationToken = default)
        {
            FindByPublisherCallCount++;

            var candidates = new List<MarketListing>();
            if (listing is not null)
                candidates.Add(listing);

            candidates.AddRange(AdditionalListings);

            IReadOnlyList<MarketListing> result = candidates
                .Where(candidate =>
                    candidate.PublisherUserId == publisherUserId)
                .ToArray();

            return Task.FromResult(result);
        }

        public MarketListing? AddedListing { get; private set; }

        public Task AddAsync(
            MarketListing listing,
            CancellationToken cancellationToken = default)
        {
            AddedListing = listing;
            return Task.CompletedTask;
        }

        public bool SaveAccepted { get; set; } = true;

        public long? LastExpectedVersion { get; private set; }

        public Task<bool> TrySaveAsync(
            MarketListing listing,
            long expectedVersion,
            CancellationToken cancellationToken = default)
        {
            SavedListing = listing;
            LastExpectedVersion = expectedVersion;
            return Task.FromResult(SaveAccepted);
        }
    }

    public sealed class StubPropertyExistenceChecker(
        bool exists)
        : IPropertyExistenceChecker
    {
        public int CallCount { get; private set; }

        public Task<bool> ExistsAsync(
            Guid propertyId,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(exists);
        }
    }

    public sealed class StubPropertyListingAuthorizationChecker(
        bool isAuthorized)
        : IPropertyListingAuthorizationChecker
    {
        public int CallCount { get; private set; }

        public Task<bool> CanCreateListingAsync(
            Guid propertyId,
            Guid actorUserId,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(isAuthorized);
        }
    }
}
