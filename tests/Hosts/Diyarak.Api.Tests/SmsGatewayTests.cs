using System.Net;
using Diyarak.Api.Messaging;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SmsGatewayTests
{
    private const string Primary = HttpSmsGatewayOptions.SectionName;
    private const string Fallback = SmsGatewayServiceCollectionExtensions.FallbackSectionName;
    private static readonly PhoneNumber Phone = PhoneNumber.Create("+963912345678");

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Primary_failure_moves_to_the_fallback_which_keeps_delivering_while_the_primary_rests()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.InternalServerError);
        var fallback = new FakeSmsProvider(HttpStatusCode.OK);
        SmsGateway gateway = Gateway((Primary, Options("primary.example.test"), primary), (Fallback, Options("fallback.example.test"), fallback));

        await gateway.SendAsync(Phone, "123456");
        Assert.Equal((1, 1), (primary.Hits, fallback.Hits));

        await gateway.SendAsync(Phone, "234567");
        _time.Advance(SmsGateway.RestPeriod - TimeSpan.FromSeconds(1));
        await gateway.SendAsync(Phone, "345678");
        Assert.Equal((1, 3), (primary.Hits, fallback.Hits));

        primary.Status = HttpStatusCode.OK;
        _time.Advance(TimeSpan.FromSeconds(1));
        await gateway.SendAsync(Phone, "456789");
        Assert.Equal((2, 3), (primary.Hits, fallback.Hits));
    }

    [Fact]
    public async Task Resting_primary_is_still_tried_when_the_fallback_fails()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.InternalServerError);
        var fallback = new FakeSmsProvider(HttpStatusCode.OK);
        SmsGateway gateway = Gateway((Primary, Options("primary.example.test"), primary), (Fallback, Options("fallback.example.test"), fallback));
        await gateway.SendAsync(Phone, "123456");

        primary.Status = HttpStatusCode.OK;
        fallback.Status = HttpStatusCode.BadGateway;
        await gateway.SendAsync(Phone, "234567");

        Assert.Equal((2, 2), (primary.Hits, fallback.Hits));
        Assert.True(fallback.LastRequestAt < primary.LastRequestAt);
    }

    [Fact]
    public async Task Every_provider_failing_is_one_delivery_failure_naming_them_without_secrets()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.InternalServerError);
        var fallback = new FakeSmsProvider(HttpStatusCode.OK) { Unreachable = true };
        SmsGateway gateway = Gateway((Primary, Options("primary.example.test"), primary), (Fallback, Options("fallback.example.test"), fallback));

        OtpDeliveryException failure = await Assert.ThrowsAsync<OtpDeliveryException>(() => gateway.SendAsync(Phone, "123456"));

        Assert.Equal((1, 1), (primary.Hits, fallback.Hits));
        Assert.Contains($"{Primary}: The SMS gateway rejected the request with HTTP 500.", failure.Message, StringComparison.Ordinal);
        Assert.Contains($"{Fallback}: The SMS gateway could not be reached.", failure.Message, StringComparison.Ordinal);
        foreach (string secret in new[] { "123456", "912345678", "primary.example.test-secret", "fallback.example.test-secret" })
            Assert.DoesNotContain(secret, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_single_provider_is_asked_once_and_its_failure_kept_as_it_was()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.ServiceUnavailable);
        SmsGateway gateway = Gateway((Primary, Options("primary.example.test"), primary));

        OtpDeliveryException failure = await Assert.ThrowsAsync<OtpDeliveryException>(() => gateway.SendAsync(Phone, "123456"));
        Assert.Equal("The SMS gateway rejected the request with HTTP 503.", failure.Message);
        Assert.Equal(1, primary.Hits);

        // Resting does not skip the only provider.
        primary.Status = HttpStatusCode.OK;
        await gateway.SendAsync(Phone, "234567");
        Assert.Equal(2, primary.Hits);
    }

    [Fact]
    public async Task Text_goes_only_through_providers_that_take_a_message()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.OK);
        var fallback = new FakeSmsProvider(HttpStatusCode.OK);
        SmsGateway gateway = Gateway(
            (Primary, Options("primary.example.test", textTemplate: "{code}"), primary),
            (Fallback, Options("fallback.example.test"), fallback));

        Assert.True(gateway.SupportsText);
        await gateway.SendTextAsync(Phone, "ديارك: تنبيه");
        await gateway.SendAsync(Phone, "123456");
        Assert.Equal((1, 1), (primary.Hits, fallback.Hits));
        Assert.Contains("123456", primary.LastQuery, StringComparison.Ordinal);

        SmsGateway codesOnly = Gateway((Primary, Options("primary.example.test", textTemplate: "{code}"), primary));
        Assert.False(codesOnly.SupportsText);
        await Assert.ThrowsAsync<InvalidOperationException>(() => codesOnly.SendTextAsync(Phone, "ديارك: تنبيه"));
    }

    [Fact]
    public async Task Cancelling_the_caller_does_not_rest_the_provider()
    {
        var primary = new FakeSmsProvider(HttpStatusCode.OK) { Delay = TimeSpan.FromSeconds(30) };
        var fallback = new FakeSmsProvider(HttpStatusCode.OK);
        SmsGateway gateway = Gateway((Primary, Options("primary.example.test"), primary), (Fallback, Options("fallback.example.test"), fallback));

        using var cancelled = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => gateway.SendAsync(Phone, "123456", cancelled.Token));

        primary.Delay = null;
        await gateway.SendAsync(Phone, "234567");
        Assert.Equal((2, 0), (primary.Hits, fallback.Hits));
    }

    private SmsGateway Gateway(params (string Section, HttpSmsGatewayOptions Options, FakeSmsProvider Handler)[] providers) =>
        new(
            [.. providers.Select(provider => new SmsProvider(provider.Section, provider.Options))],
            new FakeClientFactory(providers.ToDictionary(provider => $"sms:{provider.Section}", provider => (HttpMessageHandler)provider.Handler)),
            _time,
            NullLogger<SmsGateway>.Instance);

    private static HttpSmsGatewayOptions Options(string host, string textTemplate = "{message}") => new()
    {
        Endpoint = new Uri($"https://{host}/send"),
        Method = "GET",
        Encoding = HttpSmsGatewayEncoding.Query,
        ApiKey = $"{host}-secret",
        Parameters = new() { ["to"] = "{phoneLocal}", ["text"] = textTemplate, ["key"] = "{apiKey}" },
    };

    private sealed class FakeClientFactory(Dictionary<string, HttpMessageHandler> handlers) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handlers[name], disposeHandler: false);
    }
}

/// <summary>An SMS provider that answers with <see cref="Status"/> and counts what it was asked.</summary>
internal sealed class FakeSmsProvider(HttpStatusCode status) : HttpMessageHandler
{
    private int _hits;
    private long _lastRequestTicks;

    public HttpStatusCode Status { get; set; } = status;

    public bool Unreachable { get; set; }

    public TimeSpan? Delay { get; set; }

    public int Hits => Volatile.Read(ref _hits);

    public long LastRequestAt => Interlocked.Read(ref _lastRequestTicks);

    public string LastQuery { get; private set; } = string.Empty;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _hits);
        Interlocked.Exchange(ref _lastRequestTicks, System.Diagnostics.Stopwatch.GetTimestamp());
        LastQuery = Uri.UnescapeDataString(request.RequestUri?.Query ?? string.Empty);

        if (Delay is { } delay)
            await Task.Delay(delay, cancellationToken);

        if (Unreachable)
            throw new HttpRequestException("Connection refused");

        return new HttpResponseMessage(Status) { Content = new StringContent("ok") };
    }
}
