using Diyarak.Api.Messaging;
using Diyarak.Platform.Messaging.Smtp.Tests;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class EmailTrialTests
{
    private const string Password = "secret-password";

    [Fact]
    public async Task A_message_goes_to_the_first_moderator()
    {
        await using var server = new FakeSmtpServer();

        (int exit, string output) = await RunAsync(null, server.Port);

        Assert.Equal(0, exit);
        Assert.Contains(EmailTrial.Code, Assert.Single(server.Messages), StringComparison.Ordinal);
        Assert.Contains("RCPT TO:<first@example.test>", string.Join('\n', server.Commands), StringComparison.Ordinal);
        // A message that was taken may still end among the unwanted ones.
        Assert.Contains("SPF", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AUTH", "535 5.7.8 no secret-password \u001b[2J end", "__Password")]
    [InlineData("MAIL", "550 5.7.1 no", "__From")]
    [InlineData("RCPT", "550 5.1.1 no", "المستلم")]
    [InlineData("DATA", "554 5.7.0 no", "حدّ الإرسال")]
    public async Task A_refusal_is_shown_without_the_password_and_says_what_may_be_wrong(string command, string answer, string hint)
    {
        await using var server = new FakeSmtpServer();
        server.Answers[command] = answer;

        (int exit, string output) = await RunAsync("Other@Example.test", server.Port);

        Assert.Equal(1, exit);
        Assert.Contains("other@example.test", output, StringComparison.Ordinal);
        Assert.Contains("no", output, StringComparison.Ordinal);
        Assert.Contains(hint, output, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, output, StringComparison.Ordinal);
        Assert.DoesNotContain('\u001b', output);
    }

    [Fact]
    public async Task Nothing_is_sent_without_an_address_or_with_a_setting_that_is_wrong()
    {
        await using var server = new FakeSmtpServer();

        (int noAddress, _) = await RunAsync("12", server.Port);
        (int noSender, string output) = await RunAsync(null, server.Port, ("Messaging:Email:From", ""));

        Assert.Equal((1, 1), (noAddress, noSender));
        Assert.Contains("Messaging:Email:From", output, StringComparison.Ordinal);
        Assert.Empty(server.Commands);
    }

    private static async Task<(int Exit, string Output)> RunAsync(string? address, int port, params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?>
        {
            ["Moderation:ModeratorEmails:0"] = "first@example.test",
            ["Messaging:Email:Host"] = "127.0.0.1",
            ["Messaging:Email:Port"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Messaging:Email:Security"] = "None",
            ["Messaging:Email:Username"] = "no-reply@example.test",
            ["Messaging:Email:Password"] = Password,
            ["Messaging:Email:From"] = "no-reply@example.test",
        };
        foreach ((string key, string value) in settings)
            values[key] = value;

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        await using var output = new StringWriter();
        int exit = await EmailTrial.RunAsync(address, configuration, output, allowInsecure: true);
        return (exit, output.ToString());
    }
}
