using Diyarak.Api.Messaging;
using Diyarak.Market.Application;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Smtp;
using Diyarak.Platform.Messaging.Smtp.Tests;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class MessageDeliveriesTests
{
    [Theory]
    [InlineData("QUIT", "221 bye", MessageDelivery.Sent)]
    [InlineData("RCPT", "550 5.1.1 unknown", MessageDelivery.Unreachable)]
    [InlineData("RCPT", "450 Mail send limit exceeded.", MessageDelivery.Deferred)]
    [InlineData("AUTH", "535 5.7.8 wrong password", MessageDelivery.Deferred)]
    public async Task A_message_that_can_wait_is_told_apart_from_one_that_nobody_gets(string command, string answer, MessageDelivery expected)
    {
        await using var server = new FakeSmtpServer();
        server.Answers[command] = answer;

        Assert.Equal(expected, await DeliverAsync(server));
    }

    [Fact]
    public async Task A_message_that_the_server_refuses_for_good_is_a_failure()
    {
        await using var server = new FakeSmtpServer();
        server.Answers["."] = "554 5.7.1 looks like spam";

        await Assert.ThrowsAsync<OtpDeliveryException>(() => DeliverAsync(server));
    }

    private static Task<MessageDelivery> DeliverAsync(FakeSmtpServer server) =>
        new SmtpEmailSender(new SmtpOptions { Host = "127.0.0.1", Port = server.Port, Security = SmtpSecurity.None, Username = "u", Password = "p", From = "no-reply@example.test" })
            .DeliverAsync(EmailAddress.Create("name@example.test"), new EmailMessage("subject", "text"), NullLogger.Instance, CancellationToken.None);
}
