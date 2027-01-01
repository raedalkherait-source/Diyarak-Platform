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
using Diyarak.Platform.Messaging.Smtp;
using Diyarak.Platform.Messaging.Smtp.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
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

public sealed class EmailAuthenticationEndpointTests
{
    private const string Email = "u963912345678@example.test";
    private const string EmailIssuer = "https://auth.diyarak.test";
    private const string EmailAudience = "diyarak-api";
    private const string OidcIssuer = "https://issuer.example.test";

    private static readonly string EmailSigningKey =
        Convert.ToBase64String(Enumerable.Range(1, 32).Select(static value => (byte)value).ToArray());

    private static readonly SymmetricSecurityKey OidcSigningKey =
        new(Enumerable.Range(100, 32).Select(static value => (byte)value).ToArray());

    [Fact]
    public async Task Email_sign_in_issues_token_accepted_by_management_routes()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage requested = await client.PostAsJsonAsync(
            "/api/auth/email/request",
            new { email = Email });

        Assert.Equal(HttpStatusCode.Accepted, requested.StatusCode);
        Assert.Equal("no-store", requested.Headers.CacheControl?.ToString());
        (EmailAddress sentTo, string code) = Assert.Single(factory.Sender.Sent);
        Assert.Equal(Email, sentTo.Value);

        HttpResponseMessage verified = await client.PostAsJsonAsync(
            "/api/auth/email/verify",
            new { email = Email, code });

        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        Assert.Equal("no-store", verified.Headers.CacheControl?.ToString());

        using JsonDocument body = JsonDocument.Parse(await verified.Content.ReadAsStringAsync());
        string accessToken = body.RootElement.GetProperty("accessToken").GetString()!;
        Guid userId = body.RootElement.GetProperty("userId").GetGuid();
        Assert.Equal("Bearer", body.RootElement.GetProperty("tokenType").GetString());
        Assert.True(body.RootElement.GetProperty("isNewUser").GetBoolean());

        JsonWebToken token = new JsonWebTokenHandler().ReadJsonWebToken(accessToken);
        Assert.Equal(EmailIssuer, token.Issuer);
        Assert.Equal(userId.ToString("D"), token.Subject);
        Assert.Equal("at+jwt", token.Typ);
        Assert.DoesNotContain(Email, accessToken, StringComparison.Ordinal);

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

        await client.PostAsJsonAsync("/api/auth/email/request", new { email = Email });
        HttpResponseMessage verified = await client.PostAsJsonAsync(
            "/api/auth/email/verify",
            new { email = Email, code = factory.Sender.Sent[0].Code });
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
            await client.PostAsJsonAsync("/api/auth/email/request", new { email = Email });
            HttpResponseMessage verified = await client.PostAsJsonAsync(
                "/api/auth/email/verify",
                new { email = Email, code = factory.Sender.Sent[index].Code });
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
        const string newEmail = "u963933269269@example.test";
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/email")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/email/change-code", new { email = newEmail })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/email/change", new { email = newEmail, code = "123456" })).StatusCode);

        (string here, _) = await SignInAsync(client, factory, Email, null);
        (string other, _) = await SignInAsync(client, factory, Email, null);

        using HttpResponseMessage same = await PostAsync("/api/auth/email/change-code", new { email = Email });
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        await AssertProblemCodeAsync(same, EmailAuthenticationErrors.SameEmail.Code);

        Assert.Equal(HttpStatusCode.Accepted, (await PostAsync("/api/auth/email/change-code", new { email = newEmail })).StatusCode);
        (EmailAddress sentTo, string code) = factory.Sender.Sent[^1];
        Assert.Equal(newEmail, sentTo.Value);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync("/api/auth/email/change", new { email = newEmail, code })).StatusCode);

        using HttpResponseMessage mine = await SendAsync(client, HttpMethod.Get, "/api/auth/email", here);
        Assert.Equal("no-store", mine.Headers.CacheControl?.ToString());
        Assert.Contains(newEmail, await mine.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/api/auth/email", other)).StatusCode);

        async Task<HttpResponseMessage> PostAsync(string path, object body)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", here);
            return await client.SendAsync(request);
        }
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("https://www.example.test", "https://www.example.test/contact")]
    public void The_old_address_is_told_where_to_ask(string? portal, string? link) =>
        Assert.Equal(link, Diyarak.Api.Authentication.Email.EmailChangeNotice.Changed(portal is null ? null : new Uri(portal)).Link?.AbsoluteUri);

    [Fact]
    public async Task Signed_in_devices_are_listed_and_one_can_be_signed_out()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();
        const string AndroidChrome = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";
        const string WindowsEdge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/api/auth/sessions/{Guid.NewGuid()}")).StatusCode);

        (string emailAccess, string emailRefresh) = await SignInAsync(client, factory, Email, AndroidChrome);
        (string laptopAccess, string laptopRefresh) = await SignInAsync(client, factory, Email, WindowsEdge);
        string emailSession = new JsonWebTokenHandler().ReadJsonWebToken(emailAccess).GetClaim("sid").Value;
        Assert.StartsWith(Guid.Parse(emailSession).ToString("N") + ".", emailRefresh, StringComparison.Ordinal);

        using (HttpResponseMessage listed = await SendAsync(client, HttpMethod.Get, "/api/auth/sessions", emailAccess))
        {
            Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
            Assert.Equal("no-store", listed.Headers.CacheControl?.ToString());
            using JsonDocument body = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
            JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
            Assert.Equal(2, items.Length);
            JsonElement email = items.Single(item => item.GetProperty("id").GetString() == emailSession);
            Assert.True(email.GetProperty("isCurrent").GetBoolean());
            Assert.Equal(("chrome", "android"), (email.GetProperty("browser").GetString(), email.GetProperty("platform").GetString()));
            JsonElement laptop = items.Single(item => item.GetProperty("id").GetString() != emailSession);
            Assert.False(laptop.GetProperty("isCurrent").GetBoolean());
            Assert.Equal(("edge", "windows"), (laptop.GetProperty("browser").GetString(), laptop.GetProperty("platform").GetString()));
        }

        string laptopSession = new JsonWebTokenHandler().ReadJsonWebToken(laptopAccess).GetClaim("sid").Value;
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/auth/sessions/{laptopSession}", emailAccess)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = laptopRefresh })).StatusCode);

        // The device's access token ends with its session, not up to an hour later (ADR-0162).
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, "/api/auth/sessions", laptopAccess)).StatusCode);

        HttpResponseMessage again = await SendAsync(client, HttpMethod.Delete, $"/api/auth/sessions/{laptopSession}", emailAccess);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        await AssertProblemCodeAsync(again, SessionErrors.NotFound.Code);

        // Someone else cannot sign this email out, and learns nothing about the session.
        (string otherAccess, _) = await SignInAsync(client, factory, "u963923456789@example.test", userAgent: null);
        HttpResponseMessage foreign = await SendAsync(client, HttpMethod.Delete, $"/api/auth/sessions/{emailSession}", otherAccess);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/session/refresh", new { refreshToken = emailRefresh })).StatusCode);

        using HttpResponseMessage others = await SendAsync(client, HttpMethod.Get, "/api/auth/sessions", otherAccess);
        using JsonDocument otherBody = JsonDocument.Parse(await others.Content.ReadAsStringAsync());
        JsonElement only = Assert.Single(otherBody.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, only.GetProperty("browser").ValueKind);
    }

    private static async Task<(string Access, string Refresh)> SignInAsync(HttpClient client, TestApiFactory factory, string email, string? userAgent)
    {
        await client.PostAsJsonAsync("/api/auth/email/request", new { email = email });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/email/verify")
        {
            Content = JsonContent.Create(new { email = email, code = factory.Sender.Sent[^1].Code }),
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

        await client.PostAsJsonAsync("/api/auth/email/request", new { email = Email });
        string wrongCode = factory.Sender.Sent[0].Code == "000000" ? "111111" : "000000";

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/email/verify",
            new { email = Email, code = wrongCode });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(response, EmailAuthenticationErrors.VerificationFailed.Code);
    }

    [Fact]
    public async Task Invalid_email_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/email/request",
            new { email = "0912345678" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(response, EmailAuthenticationErrors.InvalidEmail.Code);
        Assert.Empty(factory.Sender.Sent);
    }

    [Fact]
    public async Task Per_email_throttle_returns_429()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        for (int i = 0; i < RequestEmailVerificationUseCase.MaximumCodesPerWindow; i++)
        {
            Assert.Equal(
                HttpStatusCode.Accepted,
                (await client.PostAsJsonAsync("/api/auth/email/request", new { email = Email })).StatusCode);
        }

        HttpResponseMessage throttled = await client.PostAsJsonAsync(
            "/api/auth/email/request",
            new { email = Email });

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        await AssertProblemCodeAsync(throttled, EmailAuthenticationErrors.TooManyRequests.Code);
    }

    [Fact]
    public async Task Otp_endpoints_have_stricter_per_client_rate_limit()
    {
        using var factory = new TestApiFactory(otpPermitLimit: 2);
        using HttpClient client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/email/request", new { email = "u963911111111@example.test" });
        await client.PostAsJsonAsync("/api/auth/email/request", new { email = "u963922222222@example.test" });

        HttpResponseMessage rejected = await client.PostAsJsonAsync(
            "/api/auth/email/request",
            new { email = "u963933333333@example.test" });

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(2, factory.Sender.Sent.Count);

        // Whoever has a code already can still enter it.
        HttpResponseMessage verified = await client.PostAsJsonAsync(
            "/api/auth/email/verify",
            new { email = "u963911111111@example.test", code = factory.Sender.Sent[0].Code });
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
        string[] emails = ["u963911111111@example.test", "u963922222222@example.test"];
        for (int i = 0; i < users.Length; i++)
        {
            await users[i].PostAsJsonAsync("/api/auth/email/request", new { email = emails[i] });
            HttpResponseMessage verified = await users[i].PostAsJsonAsync("/api/auth/email/verify", new { email = emails[i], code = factory.Sender.Sent[i].Code });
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
            EmailIssuer,
            EmailAudience,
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

        Guid emailUserId = Guid.NewGuid();
        factory.Store.Mappings[new ExternalIdentity(EmailIssuer, emailUserId.ToString("D"))] = emailUserId;

        Guid oidcUserId = Guid.NewGuid();
        factory.Store.Mappings[new ExternalIdentity(OidcIssuer, "oidc-subject")] = oidcUserId;

        string emailToken = CreateToken(
            EmailIssuer,
            EmailAudience,
            emailUserId.ToString("D"),
            new SymmetricSecurityKey(Convert.FromBase64String(EmailSigningKey)));

        string oidcToken = CreateToken(
            OidcIssuer,
            EmailAudience,
            "oidc-subject",
            OidcSigningKey);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", emailToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/market/properties")).StatusCode);
        Assert.Equal(emailUserId, factory.Properties.LastOwnerUserId);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", oidcToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/market/properties")).StatusCode);
        Assert.Equal(oidcUserId, factory.Properties.LastOwnerUserId);

        // A token claiming the platform issuer but signed with the OIDC key must not pass.
        string forged = CreateToken(EmailIssuer, EmailAudience, emailUserId.ToString("D"), OidcSigningKey);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", forged);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/properties")).StatusCode);
    }

    [Fact]
    public async Task Email_routes_are_not_mapped_when_disabled()
    {
        using var factory = new TestApiFactory(emailEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/auth/email/request",
            new { email = Email });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delivery_failure_returns_503_with_stable_code()
    {
        using var factory = new TestApiFactory();
        factory.Sender.Fail = true;
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/email/request", new { email = Email });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await AssertProblemCodeAsync(response, EmailAuthenticationErrors.DeliveryFailed.Code);
    }

    [Fact]
    public void A_mail_server_is_allowed_in_production_and_registered()
    {
        using var factory = new TestApiFactory(environment: "Production", otpSender: "Smtp", extraSettings: MailServer(587, "StartTls"), replaceSender: false);

        using HttpClient client = factory.CreateClient();

        Assert.IsType<SmtpEmailSender>(factory.Services.CreateScope().ServiceProvider.GetRequiredService<IOtpSender>());
    }

    [Fact]
    public void A_mail_server_without_tls_stops_the_start_in_production()
    {
        using var factory = new TestApiFactory(environment: "Production", otpSender: "Smtp", extraSettings: MailServer(587, "None"), replaceSender: false);

        Assert.Contains("Messaging:Email:Security", Assert.ThrowsAny<Exception>(() => factory.CreateClient()).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AUTH", "535 5.7.8 wrong password", HttpStatusCode.ServiceUnavailable, "identity.email.delivery_failed")]
    [InlineData("RCPT", "550 5.7.1 relaying denied", HttpStatusCode.ServiceUnavailable, "identity.email.delivery_failed")]
    [InlineData("RCPT", "550 5.1.1 unknown", HttpStatusCode.BadRequest, "identity.email.address_refused")]
    public async Task A_refusing_mail_server_is_asked_once_per_code_and_the_answer_says_whose_fault_it_is(
        string command, string answer, HttpStatusCode status, string code)
    {
        await using var server = new FakeSmtpServer();
        server.Answers[command] = answer;
        using var factory = new TestApiFactory(otpSender: "Smtp", otpPermitLimit: 1000, extraSettings: MailServer(server.Port, "None"), replaceSender: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(index => client.PostAsJsonAsync("/api/auth/email/request", new { email = $"user{index}@example.test" })));

        Assert.All(responses, response => Assert.Equal(status, response.StatusCode));
        await AssertProblemCodeAsync(responses[^1], code);
        Assert.Equal(20, server.Commands.Count(line => line.StartsWith(command, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Codes_that_nobody_uses_leave_half_of_the_mailbox_to_people_with_an_account()
    {
        await using var server = new FakeSmtpServer();
        Dictionary<string, string?> settings = MailServer(server.Port, "None");
        settings["Messaging:Email:HourlyLimit"] = "10";
        using var factory = new TestApiFactory(otpSender: "Smtp", otpPermitLimit: 1000, extraSettings: settings, replaceSender: false);
        using HttpClient client = factory.CreateClient();

        for (int index = 0; index < 5; index++)
            Assert.Equal(HttpStatusCode.Accepted, (await AskAsync(index)).StatusCode);

        HttpResponseMessage sixth = await AskAsync(5);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, sixth.StatusCode);
        await AssertProblemCodeAsync(sixth, "identity.email.new_addresses_paused");

        Task<HttpResponseMessage> AskAsync(int index) =>
            client.PostAsJsonAsync("/api/auth/email/request", new { email = $"user{index}@example.test" });
    }

    private static Dictionary<string, string?> MailServer(int port, string security) => new()
    {
        ["Messaging:Email:Host"] = "127.0.0.1",
        ["Messaging:Email:Port"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["Messaging:Email:Security"] = security,
        ["Messaging:Email:Username"] = "no-reply@example.test",
        ["Messaging:Email:Password"] = "test-password",
        ["Messaging:Email:From"] = "no-reply@example.test",
    };

    [Theory]
    [InlineData("Production", "DevelopmentLog", null)]
    [InlineData("Development", "Twilio", null)]
    [InlineData("Development", "DevelopmentLog", "c2hvcnQ=")]
    public void Unsafe_email_configuration_fails_at_startup(
        string environment,
        string sender,
        string? signingKey)
    {
        using var factory = new TestApiFactory(
            environment: environment,
            otpSender: sender,
            signingKey: signingKey ?? EmailSigningKey);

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
        bool emailEnabled = true,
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
                            ["Authentication:Audience"] = EmailAudience,
                            ["Authentication:Email:Enabled"] = emailEnabled.ToString(),
                            ["Authentication:Email:Issuer"] = EmailIssuer,
                            ["Authentication:Email:Audience"] = EmailAudience,
                            ["Authentication:Email:SigningKey"] = signingKey ?? EmailSigningKey,
                            ["Authentication:Email:OtpSender"] = otpSender,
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

                    services.RemoveAll<IEmailChangeNotifier>();
                    services.AddSingleton<IEmailChangeNotifier>(new NullEmailChangeNotifier());
                    services.AddAccountTransfers();
                    services.RemoveAll<IEmailVerificationChallengeRepository>();
                    services.RemoveAll<IEmailAccountRepository>();
                    services.RemoveAll<IIdentityUnitOfWork>();
                    services.AddSingleton<IEmailVerificationChallengeRepository>(Store);
                    services.AddSingleton<IEmailAccountRepository>(Store);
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
                    services.RemoveAll<IAccountEmailLookup>();
                    services.AddSingleton<IAccountEmailLookup>(new NullEmailLookup());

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
        public List<(EmailAddress Email, string Code)> Sent { get; } = [];

        public bool Fail { get; set; }

        public Task SendAsync(EmailAddress email, string code, CancellationToken cancellationToken = default)
        {
            if (Fail)
                throw new OtpDeliveryException("gateway down");

            lock (Sent)
                Sent.Add((email, code));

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
        : IEmailVerificationChallengeRepository,
          IEmailAccountRepository,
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
        private readonly Dictionary<Guid, EmailVerificationChallenge> _challenges = [];
        private readonly Dictionary<string, EmailAccount> _accounts = [];

        public Dictionary<ExternalIdentity, Guid> Mappings { get; } = [];

        public Task AddAsync(EmailVerificationChallenge challenge, CancellationToken cancellationToken = default) =>
            Stage(() => _challenges[challenge.Id] = challenge);

        public Task<IReadOnlyList<EmailVerificationChallenge>> GetIssuedSinceAsync(EmailAddress email, DateTimeOffset since, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult<IReadOnlyList<EmailVerificationChallenge>>(
                    [.. _challenges.Values.Where(challenge => challenge.Email == email && challenge.IssuedAt >= since).OrderByDescending(challenge => challenge.IssuedAt)]);
            }
        }

        public Task<int> CountIssuedSinceAsync(EmailAddress email, DateTimeOffset since, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _challenges.Values.Count(
                        challenge => challenge.Email == email && challenge.IssuedAt >= since));
            }
        }

        public Task<int> CountUnusedByNewAddressesSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _challenges.Values.Count(
                        challenge => challenge is { DeliveryFailed: false, ConsumedAt: null } &&
                            challenge.IssuedAt >= since &&
                            !_accounts.ContainsKey(challenge.Email.Value)));
            }
        }

        public Task UpdateAsync(EmailVerificationChallenge challenge, CancellationToken cancellationToken = default) =>
            Stage(() => _challenges[challenge.Id] = challenge);

        public Task<EmailAccount?> FindAsync(EmailAddress email, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(_accounts.GetValueOrDefault(email.Value));
        }

        public Task AddAsync(EmailAccount account, ExternalIdentity tokenIdentity, CancellationToken cancellationToken = default) =>
            Stage(
                () =>
                {
                    _accounts[account.Email.Value] = account;
                    Mappings[tokenIdentity] = account.UserId;
                });

        public Task<EmailAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(_accounts.Values.SingleOrDefault(account => account.UserId == userId));
        }

        public Task ChangeEmailAsync(EmailAccount account, EmailAddress newEmail, CancellationToken cancellationToken = default) =>
            Stage(
                () =>
                {
                    _accounts.Remove(account.Email.Value);
                    _accounts[newEmail.Value] = account.WithEmail(newEmail);
                });

        public Task<Result<T>> ExecuteAloneAsync<T>(EmailAddress email, Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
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
        public string Issuer => EmailIssuer;

        public IssuedAccessToken Issue(Guid userId, Guid? sessionId = null)
        {
            DateTimeOffset expires = DateTimeOffset.UtcNow.AddMinutes(5);
            string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = EmailIssuer,
                Audience = EmailAudience,
                IssuedAt = DateTime.UtcNow,
                NotBefore = DateTime.UtcNow,
                Expires = expires.UtcDateTime,
                TokenType = "at+jwt",
                Subject = new ClaimsIdentity(
                    sessionId is { } sid
                        ? [new Claim("sub", userId.ToString("D")), new Claim("sid", sid.ToString("D"))]
                        : [new Claim("sub", userId.ToString("D"))]),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Convert.FromBase64String(EmailSigningKey)),
                    SecurityAlgorithms.HmacSha256),
            });
            return new(token, expires);
        }
    }
}
