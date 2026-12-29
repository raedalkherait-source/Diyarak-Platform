using System.Net;
using Diyarak.Api.Messaging;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SmsTrialTests
{
    private const string Key = "secret key/1";

    [Fact]
    public async Task A_message_goes_to_the_first_moderator_and_the_answer_is_shown_without_the_key()
    {
        var provider = new Provider(HttpStatusCode.OK, "queued\r\nkey=secret%20key%2F1 SECRET KEY/1 \u001b[2J end");

        (int exit, string output) = await RunAsync(null, provider);

        Assert.Equal(0, exit);
        Assert.Contains("to=0912345678", provider.Query, StringComparison.Ordinal);
        Assert.Contains(SmsTrial.Code, provider.Query, StringComparison.Ordinal);
        Assert.Contains("queued key=*** *** [2J end", output, StringComparison.Ordinal);
        Assert.DoesNotContain('\u001b', output);
        Assert.DoesNotContain("secret", output, StringComparison.OrdinalIgnoreCase);
        // Nothing tells the platform a refusal with 200 from a success yet.
        Assert.Contains("Messaging__Sms__Http__SuccessBodyContains", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "__ApiKey")]
    [InlineData(HttpStatusCode.PaymentRequired, "رصيدك")]
    [InlineData(HttpStatusCode.NotFound, "__Endpoint")]
    [InlineData(HttpStatusCode.BadRequest, "__Parameters__")]
    [InlineData(HttpStatusCode.BadGateway, "الخلل عنده")]
    public async Task A_refusal_says_what_may_be_wrong(HttpStatusCode status, string hint)
    {
        (int exit, string output) = await RunAsync("0998765432", new Provider(status, "no"));

        Assert.Equal(1, exit);
        Assert.Contains("+963998765432", output, StringComparison.Ordinal);
        Assert.Contains(hint, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_error_with_status_200_fails_once_the_text_of_a_success_is_set()
    {
        (int exit, string output) = await RunAsync(
            null, new Provider(HttpStatusCode.OK, "ERR 7"), ("Messaging:Sms:Http:SuccessBodyContains", "OK:"));

        Assert.Equal(1, exit);
        Assert.Contains("ERR 7", output, StringComparison.Ordinal);
        Assert.Contains("«OK:»", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Both_providers_are_tried_and_one_that_cannot_be_reached_fails_the_trial()
    {
        var provider = new Provider(HttpStatusCode.OK, "ok") { Missing = "second.example.test" };

        (int exit, string output) = await RunAsync(
            null,
            provider,
            ("Messaging:Sms:HttpFallback:Endpoint", "https://second.example.test/"),
            ("Messaging:Sms:HttpFallback:Parameters:to", "{phone}"),
            ("Messaging:Sms:HttpFallback:Parameters:text", "{message}"));

        Assert.Equal(1, exit);
        Assert.Contains("✓", output, StringComparison.Ordinal);
        Assert.Contains("لا يوجد خادم بالاسم second.example.test", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_is_sent_without_a_number_or_with_a_setting_that_is_wrong()
    {
        var provider = new Provider(HttpStatusCode.OK, "ok");

        (int noNumber, _) = await RunAsync("12", provider);
        (int noKey, string output) = await RunAsync(null, provider, ("Messaging:Sms:Http:ApiKey", ""));

        Assert.Equal((1, 1), (noNumber, noKey));
        Assert.Contains("Messaging:Sms:Http:ApiKey", output, StringComparison.Ordinal);
        Assert.Equal(string.Empty, provider.Query);
    }

    private static async Task<(int Exit, string Output)> RunAsync(string? phone, Provider provider, params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?>
        {
            ["Moderation:ModeratorPhoneNumbers:0"] = "+963912345678",
            ["Messaging:Sms:Http:Endpoint"] = "https://first.example.test/send",
            ["Messaging:Sms:Http:Method"] = "GET",
            ["Messaging:Sms:Http:Encoding"] = "Query",
            ["Messaging:Sms:Http:Parameters:to"] = "{phoneLocal}",
            ["Messaging:Sms:Http:Parameters:text"] = "{message}",
            ["Messaging:Sms:Http:Parameters:key"] = "{apiKey}",
            ["Messaging:Sms:Http:ApiKey"] = Key,
        };
        foreach ((string key, string value) in settings)
            values[key] = value;

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        using var client = new HttpClient(provider, disposeHandler: false);
        await using var output = new StringWriter();
        int exit = await SmsTrial.RunAsync(phone, configuration, client, output);
        return (exit, output.ToString());
    }

    private sealed class Provider(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Missing { get; init; }

        public string Query { get; private set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == Missing)
                throw new HttpRequestException(HttpRequestError.NameResolutionError);

            Query = request.RequestUri.Query;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
