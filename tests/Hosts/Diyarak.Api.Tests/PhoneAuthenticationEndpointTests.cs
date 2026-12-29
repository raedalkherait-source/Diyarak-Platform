using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class PhoneAuthenticationEndpointTests
{
    private const string Phone = "+963912345678";
    private const string PhoneIssuer = "https://auth.diyarak.test";
    private const string PhoneAudience = "diyarak-api";
    private const string OidcIssuer = "https://issuer.example.test";

    private static readonly string PhoneSigningKey =
        Convert.ToBase64String(Enumerable.Range(1, 32).Select(static value => (byte)value).ToArray());

    private static readonly SymmetricSecurityKey OidcSigningKey =
        new(Enumerable.Range(100, 32).Select(static value => (byte)value).ToArray());

    [Fact]
    public async Task Phone_sign_in_issues_token_accepted_by_management_routes()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage requested = await client.PostAsJsonAsync(
            "/api/auth/phone/request",
            new { phoneNumber = Phone });

        Assert.Equal(HttpStatusCode.Accepted, requested.StatusCode);
        Assert.Equal("no-store", requested.Headers.CacheControl?.ToString());
        (PhoneNumber sentTo, string code) = Assert.Single(factory.Sender.Sent);
        Assert.Equal(Phone, sentTo.Value);

        HttpResponseMessage verified = await client.PostAsJsonAsync(
            "/api/auth/phone/verify",
            new { phoneNumber = Phone, code });

        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        Assert.Equal("no-store", verified.Headers.CacheControl?.ToString());

        using JsonDocument body = JsonDocument.Parse(await verified.Content.ReadAsStringAsync());
        string accessToken = body.RootElement.GetProperty("accessToken").GetString()!;
        Guid userId = body.RootElement.GetProperty("userId").GetGuid();
        Assert.Equal("Bearer", body.RootElement.GetProperty("tokenType").GetString());
        Assert.True(body.RootElement.GetProperty("isNewUser").GetBoolean());

        JsonWebToken token = new JsonWebTokenHandler().ReadJsonWebToken(accessToken);
        Assert.Equal(PhoneIssuer, token.Issuer);
        Assert.Equal(userId.ToString("D"), token.Subject);
        Assert.Equal("at+jwt", token.Typ);
        Assert.DoesNotContain(Phone, accessToken, StringComparison.Ordinal);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage properties = await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.OK, properties.StatusCode);
        Assert.Equal(userId, factory.Properties.LastOwnerUserId);
    }

    [Fact]
    public async Task Refresh_token_renews_session_rotates_and_supports_logout()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = Phone });
        HttpResponseMessage verified = await client.PostAsJsonAsync(
            "/api/auth/phone/verify",
            new { phoneNumber = Phone, code = factory.Sender.Sent[0].Code });
        using JsonDocument signIn = JsonDocument.Parse(await verified.Content.ReadAsStringAsync());
        string refresh1 = signIn.RootElement.GetProperty("refreshToken").GetString()!;
        Assert.True(signIn.RootElement.GetProperty("refreshTokenExpiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddDays(29));

        HttpResponseMessage refreshed = await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = refresh1 });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal("no-store", refreshed.Headers.CacheControl?.ToString());
        using JsonDocument tokens = JsonDocument.Parse(await refreshed.Content.ReadAsStringAsync());
        string refresh2 = tokens.RootElement.GetProperty("refreshToken").GetString()!;
        string access2 = tokens.RootElement.GetProperty("accessToken").GetString()!;
        Assert.NotEqual(refresh1, refresh2);

        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/market/properties"))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access2);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request)).StatusCode);
        }

        HttpResponseMessage stale = await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = refresh1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await AssertProblemCodeAsync(stale, SessionErrors.Stale.Code);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/session/logout", new { refreshToken = refresh2 })).StatusCode);
        HttpResponseMessage afterLogout = await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = refresh2 });
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
        await AssertProblemCodeAsync(afterLogout, SessionErrors.Invalid.Code);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/session/logout", new { refreshToken = "garbage" })).StatusCode);
    }

    [Fact]
    public async Task Logout_all_requires_sign_in_and_revokes_every_session()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/session/logout-all", null)).StatusCode);

        async Task<(string Access, string Refresh)> SignIn(int index)
        {
            await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = Phone });
            HttpResponseMessage verified = await client.PostAsJsonAsync(
                "/api/auth/phone/verify",
                new { phoneNumber = Phone, code = factory.Sender.Sent[index].Code });
            using JsonDocument body = JsonDocument.Parse(await verified.Content.ReadAsStringAsync());
            return (body.RootElement.GetProperty("accessToken").GetString()!, body.RootElement.GetProperty("refreshToken").GetString()!);
        }

        (string access, string refreshA) = await SignIn(0);
        (_, string refreshB) = await SignIn(1);

        using (var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/session/logout-all"))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = refreshA })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = refreshB })).StatusCode);
    }

    [Fact]
    public async Task An_account_moves_to_another_number_and_its_other_devices_are_signed_out()
    {
        const string newPhone = "+963933269269";
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/phone")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/phone/change-code", new { phoneNumber = newPhone })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/phone/change", new { phoneNumber = newPhone, code = "123456" })).StatusCode);

        (string here, _) = await SignInAsync(client, factory, Phone, null);
        (string other, _) = await SignInAsync(client, factory, Phone, null);

        using HttpResponseMessage same = await PostAsync("/api/auth/phone/change-code", new { phoneNumber = Phone });
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        await AssertProblemCodeAsync(same, PhoneAuthenticationErrors.SameNumber.Code);

        Assert.Equal(HttpStatusCode.Accepted, (await PostAsync("/api/auth/phone/change-code", new { phoneNumber = newPhone })).StatusCode);
        (PhoneNumber sentTo, string code) = factory.Sender.Sent[^1];
        Assert.Equal(newPhone, sentTo.Value);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync("/api/auth/phone/change", new { phoneNumber = newPhone, code })).StatusCode);

        using HttpResponseMessage mine = await SendAsync(client, HttpMethod.Get, "/api/auth/phone", here);
        Assert.Equal("no-store", mine.Headers.CacheControl?.ToString());
        Assert.Contains(newPhone, await mine.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/api/auth/phone", other)).StatusCode);

        async Task<HttpResponseMessage> PostAsync(string path, object body)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", here);
            return await client.SendAsync(request);
        }
    }

    [Theory]
    [InlineData(null, "ديارك: تغيّر رقم حسابك، ولم يعد هذا الرقم يفتحه. إن لم تغيّره أنت فتواصل معنا.")]
    [InlineData("https://www.example.test", "ديارك: تغيّر رقم حسابك، ولم يعد هذا الرقم يفتحه. إن لم تغيّره أنت فتواصل معنا:\nhttps://www.example.test/contact")]
    public void The_old_number_is_told_where_to_ask(string? portal, string expected) =>
        Assert.Equal(expected, Diyarak.Api.Authentication.Phone.PhoneChangeNotice.Text(portal is null ? null : new Uri(portal)));

    [Fact]
    public async Task Signed_in_devices_are_listed_and_one_can_be_signed_out()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();
        const string AndroidChrome = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";
        const string WindowsEdge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/api/auth/sessions/{Guid.NewGuid()}")).StatusCode);

        (string phoneAccess, string phoneRefresh) = await SignInAsync(client, factory, Phone, AndroidChrome);
        (string laptopAccess, string laptopRefresh) = await SignInAsync(client, factory, Phone, WindowsEdge);
        string phoneSession = new JsonWebTokenHandler().ReadJsonWebToken(phoneAccess).GetClaim("sid").Value;
        Assert.StartsWith(Guid.Parse(phoneSession).ToString("N") + ".", phoneRefresh, StringComparison.Ordinal);

        using (HttpResponseMessage listed = await SendAsync(client, HttpMethod.Get, "/api/auth/sessions", phoneAccess))
        {
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            Assert.Equal("no-store", listed.Headers.CacheControl?.ToString());
            using JsonDocument body = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
            JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
            Assert.Equal(2, items.Length);
            JsonElement phone = items.Single(item => item.GetProperty("id").GetString() == phoneSession);
            Assert.True(phone.GetProperty("isCurrent").GetBoolean());
            Assert.Equal(("chrome", "android"), (phone.GetProperty("browser").GetString(), phone.GetProperty("platform").GetString()));
            JsonElement laptop = items.Single(item => item.GetProperty("id").GetString() != phoneSession);
            Assert.False(laptop.GetProperty("isCurrent").GetBoolean());
            Assert.Equal(("edge", "windows"), (laptop.GetProperty("browser").GetString(), laptop.GetProperty("platform").GetString()));
        }

        string laptopSession = new JsonWebTokenHandler().ReadJsonWebToken(laptopAccess).GetClaim("sid").Value;
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/auth/sessions/{laptopSession}", phoneAccess)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = laptopRefresh })).StatusCode);

        // The device's access token ends with its session, not up to an hour later (ADR-0162).
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, "/api/auth/sessions", laptopAccess)).StatusCode);

        HttpResponseMessage again = await SendAsync(client, HttpMethod.Delete, $"/api/auth/sessions/{laptopSession}", phoneAccess);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        await AssertProblemCodeAsync(again, SessionErrors.NotFound.Code);

        // Someone else cannot sign this phone out, and learns nothing about the session.
        (string otherAccess, _) = await SignInAsync(client, factory, "+963923456789", userAgent: null);
        HttpResponseMessage foreign = await SendAsync(client, HttpMethod.Delete, $"/api/auth/sessions/{phoneSession}", otherAccess);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = phoneRefresh })).StatusCode);

        using HttpResponseMessage others = await SendAsync(client, HttpMethod.Get, "/api/auth/sessions", otherAccess);
        using JsonDocument otherBody = JsonDocument.Parse(await others.Content.ReadAsStringAsync());
        JsonElement only = Assert.Single(otherBody.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, only.GetProperty("browser").ValueKind);
    }

    private static async Task<(string Access, string Refresh)> SignInAsync(HttpClient client, TestApiFactory factory, string phone, string? userAgent)
    {
        await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = phone });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/phone/verify")
        {
            Content = JsonContent.Create(new { phoneNumber = phone, code = factory.Sender.Sent[^1].Code }),
        };
        if (userAgent is not null)
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

        using HttpResponseMessage verified = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await verified.Content.ReadAsStringAsync());
        return (body.RootElement.GetProperty("accessToken").GetString()!, body.RootElement.GetProperty("refreshToken").GetString()!);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string accessToken)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.SendAsync(request);
    }

    [Fact]
    public async Task Wrong_code_returns_400_with_stable_error_code()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = Phone });
        string wrongCode = factory.Sender.Sent[0].Code == "000000" ? "111111" : "000000";

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/phone/verify",
            new { phoneNumber = Phone, code = wrongCode });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(response, PhoneAuthenticationErrors.VerificationFailed.Code);
    }

    [Fact]
    public async Task Invalid_phone_number_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/phone/request",
            new { phoneNumber = "0912345678" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(response, PhoneAuthenticationErrors.InvalidPhoneNumber.Code);
        Assert.Empty(factory.Sender.Sent);
    }

    [Fact]
    public async Task Per_phone_throttle_returns_429()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        for (int i = 0; i < RequestPhoneVerificationUseCase.MaximumCodesPerWindow; i++)
        {
            Assert.Equal(
                HttpStatusCode.Accepted,
                (await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = Phone })).StatusCode);
        }

        HttpResponseMessage throttled = await client.PostAsJsonAsync(
            "/api/auth/phone/request",
            new { phoneNumber = Phone });

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        await AssertProblemCodeAsync(throttled, PhoneAuthenticationErrors.TooManyRequests.Code);
    }

    [Fact]
    public async Task Otp_endpoints_have_stricter_per_client_rate_limit()
    {
        using var factory = new TestApiFactory(otpPermitLimit: 2);
        using HttpClient client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = "+963911111111" });
        await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = "+963922222222" });

        HttpResponseMessage rejected = await client.PostAsJsonAsync(
            "/api/auth/phone/request",
            new { phoneNumber = "+963933333333" });

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(2, factory.Sender.Sent.Count);

        // Whoever has a code already can still enter it.
        HttpResponseMessage verified = await client.PostAsJsonAsync(
            "/api/auth/phone/verify",
            new { phoneNumber = "+963911111111", code = factory.Sender.Sent[0].Code });
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
    }

    [Fact]
    public async Task Signed_in_users_behind_one_address_do_not_use_up_each_others_limit()
    {
        using var factory = new TestApiFactory(extraSettings: new()
        {
            ["RateLimiting:PermitLimit"] = "6",
            ["RateLimiting:UserPermitLimit"] = "2",
        });
        HttpClient[] users = [factory.CreateClient(), factory.CreateClient()];
        string[] phones = ["+963911111111", "+963922222222"];
        for (int i = 0; i < users.Length; i++)
        {
            await users[i].PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = phones[i] });
            HttpResponseMessage verified = await users[i].PostAsJsonAsync("/api/auth/phone/verify", new { phoneNumber = phones[i], code = factory.Sender.Sent[i].Code });
            using JsonDocument body = JsonDocument.Parse(await verified.Content.ReadAsStringAsync());
            users[i].DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        }

        // Two requests are left for the address. A made-up token counts for it, too.
        HttpClient visitor = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/")).StatusCode);
        visitor.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "made.up.token");
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await visitor.GetAsync("/")).StatusCode);

        foreach (HttpClient user in users)
        {
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/")).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await user.GetAsync("/")).StatusCode);
        }
    }

    [Fact]
    public async Task Tampered_platform_token_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        string token = CreateToken(
            PhoneIssuer,
            PhoneAudience,
            Guid.NewGuid().ToString("D"),
            new SymmetricSecurityKey(new byte[32]));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response = await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task With_oidc_enabled_both_platform_and_oidc_tokens_are_accepted()
    {
        using var factory = new TestApiFactory(oidcEnabled: true);
        using HttpClient client = factory.CreateClient();

        Guid phoneUserId = Guid.NewGuid();
        factory.Store.Mappings[new ExternalIdentity(PhoneIssuer, phoneUserId.ToString("D"))] = phoneUserId;

        Guid oidcUserId = Guid.NewGuid();
        factory.Store.Mappings[new ExternalIdentity(OidcIssuer, "oidc-subject")] = oidcUserId;

        string phoneToken = CreateToken(
            PhoneIssuer,
            PhoneAudience,
            phoneUserId.ToString("D"),
            new SymmetricSecurityKey(Convert.FromBase64String(PhoneSigningKey)));

        string oidcToken = CreateToken(
            OidcIssuer,
            PhoneAudience,
            "oidc-subject",
            OidcSigningKey);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", phoneToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/market/properties")).StatusCode);
        Assert.Equal(phoneUserId, factory.Properties.LastOwnerUserId);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", oidcToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/market/properties")).StatusCode);
        Assert.Equal(oidcUserId, factory.Properties.LastOwnerUserId);

        // A token claiming the platform issuer but signed with the OIDC key must not pass.
        string forged = CreateToken(PhoneIssuer, PhoneAudience, phoneUserId.ToString("D"), OidcSigningKey);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", forged);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/properties")).StatusCode);
    }

    [Fact]
    public async Task Phone_routes_are_not_mapped_when_disabled()
    {
        using var factory = new TestApiFactory(phoneEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/phone/request",
            new { phoneNumber = Phone });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delivery_failure_returns_503_with_stable_code()
    {
        using var factory = new TestApiFactory();
        factory.Sender.Fail = true;
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = Phone });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await AssertProblemCodeAsync(response, PhoneAuthenticationErrors.DeliveryFailed.Code);
    }

    [Fact]
    public void Http_gateway_sender_is_allowed_in_production_and_registered()
    {
        using var factory = new TestApiFactory(
            environment: "Production",
            otpSender: "HttpGateway",
            extraSettings: GatewaySettings("https://sms.example.test/send"),
            replaceSender: false);

        using HttpClient client = factory.CreateClient();

        Assert.IsType<Diyarak.Api.Messaging.SmsGateway>(
            factory.Services.CreateScope().ServiceProvider.GetRequiredService<IOtpSender>());
    }

    [Theory]
    [InlineData("http://sms.example.test/send")]
    [InlineData("not a url")]
    public void Http_gateway_with_unsafe_endpoint_fails_at_startup_in_production(string endpoint)
    {
        using var factory = new TestApiFactory(
            environment: "Production",
            otpSender: "HttpGateway",
            extraSettings: GatewaySettings(endpoint),
            replaceSender: false);

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Fact]
    public async Task Failing_provider_answers_503_to_every_request_and_is_asked_once_per_code()
    {
        // Before ADR-0106 each code was sent up to 4 times, and a burst opened the resilience
        // circuit, whose exception escaped as HTTP 500.
        var primary = new FakeSmsProvider(HttpStatusCode.InternalServerError);
        using var factory = new TestApiFactory(
            otpSender: "HttpGateway",
            otpPermitLimit: 1000,
            extraSettings: GatewaySettings("https://sms.example.test/send"),
            replaceSender: false);
        using WebApplicationFactory<Program> app = WithProviders(factory, ("Messaging:Sms:Http", primary));
        using HttpClient client = app.CreateClient();

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 40).Select(
                index => client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = $"+96393{index:D7}" })));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode));
        await AssertProblemCodeAsync(responses[^1], PhoneAuthenticationErrors.DeliveryFailed.Code);
        Assert.Equal(40, primary.Hits);
    }

    [Fact]
    public async Task Fallback_provider_delivers_codes_while_the_primary_rests()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.InternalServerError);
        var fallback = new FakeSmsProvider(HttpStatusCode.OK);
        using var factory = new TestApiFactory(
            environment: "Production",
            otpSender: "HttpGateway",
            otpPermitLimit: 1000,
            extraSettings: WithFallback(GatewaySettings("https://sms.example.test/send"), "https://backup-sms.example.test/send"),
            replaceSender: false);
        using WebApplicationFactory<Program> app = WithProviders(factory, ("Messaging:Sms:Http", primary), ("Messaging:Sms:HttpFallback", fallback));
        using HttpClient client = app.CreateClient();

        Assert.Equal(
            ["Messaging:Sms:Http", "Messaging:Sms:HttpFallback"],
            app.Services.GetRequiredService<Diyarak.Api.Messaging.SmsGateway>().Sections);

        for (int index = 0; index < 5; index++)
        {
            HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/phone/request", new { phoneNumber = $"+96394{index:D7}" });
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        Assert.Equal((1, 5), (primary.Hits, fallback.Hits));
    }

    [Fact]
    public void Unsafe_fallback_provider_fails_at_startup_naming_its_section()
    {
        using var factory = new TestApiFactory(
            environment: "Production",
            otpSender: "HttpGateway",
            extraSettings: WithFallback(GatewaySettings("https://sms.example.test/send"), "http://backup-sms.example.test/send"),
            replaceSender: false);

        Exception failure = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("Messaging:Sms:HttpFallback:Endpoint must use HTTPS.", failure.ToString(), StringComparison.Ordinal);
    }

    private static WebApplicationFactory<Program> WithProviders(
        TestApiFactory factory,
        params (string Section, FakeSmsProvider Handler)[] providers) =>
        factory.WithWebHostBuilder(
            builder => builder.ConfigureServices(
                services =>
                {
                    foreach ((string section, FakeSmsProvider handler) in providers)
                        services.AddHttpClient($"sms:{section}").ConfigurePrimaryHttpMessageHandler(() => handler);
                }));

    private static Dictionary<string, string?> WithFallback(Dictionary<string, string?> settings, string endpoint)
    {
        foreach ((string key, string? value) in GatewaySettings(endpoint))
            settings[key.Replace("Messaging:Sms:Http:", "Messaging:Sms:HttpFallback:", StringComparison.Ordinal)] = value;

        return settings;
    }

    private static Dictionary<string, string?> GatewaySettings(string endpoint) => new()
    {
        ["Messaging:Sms:Http:Endpoint"] = endpoint,
        ["Messaging:Sms:Http:Method"] = "GET",
        ["Messaging:Sms:Http:Encoding"] = "Query",
        ["Messaging:Sms:Http:ApiKey"] = "test-key",
        ["Messaging:Sms:Http:Parameters:to"] = "{phoneLocal}",
        ["Messaging:Sms:Http:Parameters:text"] = "{message}",
        ["Messaging:Sms:Http:Parameters:key"] = "{apiKey}",
    };

    [Theory]
    [InlineData("Production", "DevelopmentLog", null)]
    [InlineData("Development", "Twilio", null)]
    [InlineData("Development", "DevelopmentLog", "c2hvcnQ=")]
    public void Unsafe_phone_configuration_fails_at_startup(
        string environment,
        string sender,
        string? signingKey)
    {
        using var factory = new TestApiFactory(
            environment: environment,
            otpSender: sender,
            signingKey: signingKey ?? PhoneSigningKey);

        Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());
    }

    private static string CreateToken(
        string issuer,
        string audience,
        string subject,
        SecurityKey key)
    {
        DateTime now = DateTime.UtcNow;

        return new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = now.AddMinutes(10),
                TokenType = "at+jwt",
                Subject = new ClaimsIdentity([new Claim("sub", subject)]),
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            });
    }

    private static async Task AssertProblemCodeAsync(
        HttpResponseMessage response,
        string expectedCode)
    {
        using JsonDocument document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(expectedCode, document.RootElement.GetProperty("code").GetString());
    }

    private sealed class TestApiFactory(
        bool phoneEnabled = true,
        bool oidcEnabled = false,
        string environment = "Development",
        string otpSender = "DevelopmentLog",
        string? signingKey = null,
        int otpPermitLimit = 100,
        Dictionary<string, string?>? extraSettings = null,
        bool replaceSender = true)
        : TestApiFactoryBase
    {
        public CapturingOtpSender Sender { get; } = new();

        public InMemoryIdentityStore Store { get; } = new();

        public RecordingPropertyRepository Properties { get; } = new();

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment(environment);

            builder.ConfigureHostConfiguration(
                configuration =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Postgres"] =
                                "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                            ["Authentication:Enabled"] = oidcEnabled.ToString(),
                            ["Authentication:Issuer"] = OidcIssuer,
                            ["Authentication:Audience"] = PhoneAudience,
                            ["Authentication:Phone:Enabled"] = phoneEnabled.ToString(),
                            ["Authentication:Phone:Issuer"] = PhoneIssuer,
                            ["Authentication:Phone:Audience"] = PhoneAudience,
                            ["Authentication:Phone:SigningKey"] = signingKey ?? PhoneSigningKey,
                            ["Authentication:Phone:OtpSender"] = otpSender,
                            ["RateLimiting:Otp:PermitLimit"] =
                                otpPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        });

                    if (extraSettings is not null)
                        configuration.AddInMemoryCollection(extraSettings);
                });

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(
                services =>
                {
                    if (replaceSender)
                    {
                        services.RemoveAll<IOtpSender>();
                        services.AddSingleton<IOtpSender>(Sender);
                    }

                    services.RemoveAll<IPhoneChangeNotifier>();
                    services.AddSingleton<IPhoneChangeNotifier>(new NullPhoneChangeNotifier());
                    services.AddAccountTransfers();
                    services.RemoveAll<IPhoneVerificationChallengeRepository>();
                    services.RemoveAll<IPhoneAccountRepository>();
                    services.RemoveAll<IIdentityUnitOfWork>();
                    services.AddSingleton<IPhoneVerificationChallengeRepository>(Store);
                    services.AddSingleton<IPhoneAccountRepository>(Store);
                    services.AddSingleton<IIdentityUnitOfWork>(Store);
                    services.RemoveAll<IUserSessionRepository>();
                    services.AddSingleton<IUserSessionRepository>(Store);

                    services.RemoveAll<IExternalIdentityResolver>();
                    services.AddSingleton<IExternalIdentityResolver>(Store);

                    services.RemoveAll<IMarketPropertyRepository>();
                    services.AddSingleton<IMarketPropertyRepository>(Properties);
                    services.RemoveAll<IMarketListingRepository>();
                    services.AddSingleton<IMarketListingRepository>(new EmptyListingRepository());
                    services.RemoveAll<IListingPhotoRepository>();
                    services.AddSingleton<IListingPhotoRepository>(new EmptyListingPhotoRepository());
                    services.RemoveAll<IAgencyRepository>();
                    services.AddSingleton<IAgencyRepository>(new EmptyAgencyRepository());
                    services.RemoveAll<IAgencyPackageRepository>();
                    services.AddSingleton<IAgencyPackageRepository>(new EmptyPackageRepository());
                    services.RemoveAll<IActiveListingCounter>();
                    services.AddSingleton<IActiveListingCounter>(new ZeroActiveListingCounter());
                    services.RemoveAll<IContractorRepository>();
                    services.AddSingleton<IContractorRepository>(new EmptyContractorRepository());
                    services.RemoveAll<IReviewRepository>();
                    services.AddSingleton<IReviewRepository>(new EmptyReviewRepository());
                    services.RemoveAll<IListingFavoriteStore>();
                    services.AddSingleton<IListingFavoriteStore>(new NullFavoriteStore());
                    services.RemoveAll<IMarketTransactionRunner>();
                    services.AddSingleton<IMarketTransactionRunner>(new PassThroughTransactionRunner());
                    services.RemoveAll<IListingStatisticsStore>();
                    services.AddSingleton<IListingStatisticsStore>(new NullStatisticsStore());
                    services.RemoveAll<ISavedSearchAlertNotifier>();
                    services.AddSingleton<ISavedSearchAlertNotifier>(new NullAlertNotifier());
                    services.RemoveAll<IAccessTokenIssuer>();
                    services.AddSingleton<IAccessTokenIssuer>(new TestAccessTokenIssuer());
                    services.RemoveAll<IPublisherPhoneLookup>();
                    services.AddSingleton<IPublisherPhoneLookup>(new NullPhoneLookup());

                    services.PostConfigure<JwtBearerOptions>(
                        JwtBearerDefaults.AuthenticationScheme,
                        options =>
                        {
                            var configuration = new OpenIdConnectConfiguration { Issuer = OidcIssuer };
                            configuration.SigningKeys.Add(OidcSigningKey);
                            options.Configuration = configuration;
                            options.ConfigurationManager =
                                new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                        });
                });
        }
    }

    internal sealed class CapturingOtpSender : IOtpSender
    {
        public List<(PhoneNumber Phone, string Code)> Sent { get; } = [];

        public bool Fail { get; set; }

        public Task SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken = default)
        {
            if (Fail)
                throw new OtpDeliveryException("gateway down");

            lock (Sent)
                Sent.Add((phoneNumber, code));

            return Task.CompletedTask;
        }
    }

    internal sealed class RecordingPropertyRepository : IMarketPropertyRepository
    {
        public Guid? LastOwnerUserId { get; private set; }

        public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketProperty?>(null);

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            LastOwnerUserId = ownerUserId;
            return Task.FromResult<IReadOnlyList<MarketProperty>>([]);
        }

        public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    /// <summary>Thread-safe in-memory stand-in for the PostgreSQL identity adapters.</summary>
    internal sealed class InMemoryIdentityStore
        : IPhoneVerificationChallengeRepository,
          IPhoneAccountRepository,
          IIdentityUnitOfWork,
          IExternalIdentityResolver,
          IUserSessionRepository
    {
        private readonly Dictionary<Guid, UserSession> _sessions = [];

        public Task AddAsync(UserSession session, CancellationToken cancellationToken = default) =>
            Stage(() => _sessions[session.Id] = session);

        public Task<UserSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _sessions.TryGetValue(sessionId, out UserSession? s)
                        ? UserSession.Restore(s.Id, s.UserId, s.CurrentTokenHash, s.PreviousTokenHash, s.ReplacedTokenHash, s.CreatedAt, s.LastRotatedAt, s.ExpiresAt, s.RevokedAt, s.Device)
                        : null);
            }
        }

        public Task UpdateAsync(UserSession session, CancellationToken cancellationToken = default) =>
            Stage(() => _sessions[session.Id] = session);

        public Task RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                foreach (UserSession session in _sessions.Values.Where(item => item.UserId == userId))
                    session.Revoke(now);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<UserSession>> ListActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult<IReadOnlyList<UserSession>>(
                    [.. _sessions.Values
                        .Where(session => session.UserId == userId && session.IsActive(now))
                        .OrderByDescending(session => session.LastRotatedAt)]);
            }
        }

        private readonly Lock _gate = new();
        private readonly List<Action> _staged = [];
        private readonly Dictionary<Guid, PhoneVerificationChallenge> _challenges = [];
        private readonly Dictionary<string, PhoneAccount> _accounts = [];

        public Dictionary<ExternalIdentity, Guid> Mappings { get; } = [];

        public Task AddAsync(PhoneVerificationChallenge challenge, CancellationToken cancellationToken = default) =>
            Stage(() => _challenges[challenge.Id] = challenge);

        public Task<PhoneVerificationChallenge?> GetLatestAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _challenges.Values
                        .Where(challenge => challenge.PhoneNumber == phoneNumber)
                        .OrderByDescending(challenge => challenge.IssuedAt)
                        .FirstOrDefault());
            }
        }

        public Task<int> CountIssuedSinceAsync(PhoneNumber phoneNumber, DateTimeOffset since, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _challenges.Values.Count(
                        challenge => challenge.PhoneNumber == phoneNumber && challenge.IssuedAt >= since));
            }
        }

        public Task<int> CountUnusedByNewNumbersSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _challenges.Values.Count(
                        challenge => challenge is { DeliveryFailed: false, ConsumedAt: null } &&
                            challenge.IssuedAt >= since &&
                            !_accounts.ContainsKey(challenge.PhoneNumber.Value)));
            }
        }

        public Task UpdateAsync(PhoneVerificationChallenge challenge, CancellationToken cancellationToken = default) =>
            Stage(() => _challenges[challenge.Id] = challenge);

        public Task<PhoneAccount?> FindAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(_accounts.GetValueOrDefault(phoneNumber.Value));
        }

        public Task AddAsync(PhoneAccount account, ExternalIdentity tokenIdentity, CancellationToken cancellationToken = default) =>
            Stage(
                () =>
                {
                    _accounts[account.PhoneNumber.Value] = account;
                    Mappings[tokenIdentity] = account.UserId;
                });

        public Task<PhoneAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(_accounts.Values.SingleOrDefault(account => account.UserId == userId));
        }

        public Task ChangeNumberAsync(PhoneAccount account, PhoneNumber newNumber, CancellationToken cancellationToken = default) =>
            Stage(
                () =>
                {
                    _accounts.Remove(account.PhoneNumber.Value);
                    _accounts[newNumber.Value] = account.WithNumber(newNumber);
                });

        public Task<Result<T>> ExecuteAloneAsync<T>(PhoneNumber phoneNumber, Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public Task<bool> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                foreach (Action action in _staged)
                    action();

                _staged.Clear();
            }

            return Task.FromResult(true);
        }

        public Task<Guid?> ResolveUserIdAsync(ExternalIdentity identity, Guid? sessionId = null, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    Mappings.TryGetValue(identity, out Guid userId) &&
                    (sessionId is not { } id || _sessions.GetValueOrDefault(id)?.RevokedAt is null)
                        ? userId
                        : (Guid?)null);
            }
        }

        private Task Stage(Action action)
        {
            lock (_gate)
                _staged.Add(action);

            return Task.CompletedTask;
        }
    }

    private sealed class TestAccessTokenIssuer : IAccessTokenIssuer
    {
        public string Issuer => PhoneIssuer;

        public IssuedAccessToken Issue(Guid userId, Guid? sessionId = null)
        {
            DateTimeOffset expires = DateTimeOffset.UtcNow.AddMinutes(5);
            string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = PhoneIssuer,
                Audience = PhoneAudience,
                IssuedAt = DateTime.UtcNow,
                NotBefore = DateTime.UtcNow,
                Expires = expires.UtcDateTime,
                TokenType = "at+jwt",
                Subject = new ClaimsIdentity(
                    sessionId is { } sid
                        ? [new Claim("sub", userId.ToString("D")), new Claim("sid", sid.ToString("D"))]
                        : [new Claim("sub", userId.ToString("D"))]),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Convert.FromBase64String(PhoneSigningKey)),
                    SecurityAlgorithms.HmacSha256),
            });
            return new(token, expires);
        }
    }
}
