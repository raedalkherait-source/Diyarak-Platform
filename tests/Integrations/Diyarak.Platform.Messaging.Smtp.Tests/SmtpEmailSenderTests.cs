using System.Net;
using System.Net.Sockets;
using System.Text;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using MimeKit;
using Xunit;

namespace Diyarak.Platform.Messaging.Smtp.Tests;

public sealed class SmtpEmailSenderTests
{
    private const string Password = "secret password";
    private static readonly EmailAddress Recipient = EmailAddress.Create("someone@example.test");

    [Fact]
    public async Task A_code_arrives_in_the_subject_and_the_text_with_who_sent_it()
    {
        await using var server = new FakeSmtpServer();

        await new SmtpEmailSender(Options(server.Port)).SendAsync(Recipient, "123456");

        MimeMessage mail = Parse(Assert.Single(server.Messages));
        Assert.StartsWith("123456 ", mail.Subject, StringComparison.Ordinal);
        Assert.StartsWith("123456\n", mail.TextBody!.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains(">123456</p>", mail.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("dir=\"rtl\"", mail.HtmlBody, StringComparison.Ordinal);
        MailboxAddress from = Assert.Single(mail.From.Mailboxes);
        Assert.Equal(("ديارك", "no-reply@diyarak.test"), (from.Name, from.Address));
        Assert.Equal(Recipient.Value, Assert.Single(mail.To.Mailboxes).Address);
        Assert.EndsWith("@diyarak.test", mail.MessageId, StringComparison.Ordinal);
        Assert.Equal("auto-generated", mail.Headers["Auto-Submitted"]);
        Assert.Contains(server.Commands, command => command.StartsWith("AUTH PLAIN", StringComparison.Ordinal));
        Assert.Contains("EHLO diyarak.test", server.Commands);
        // Nobody unsubscribes from the code that lets them in.
        Assert.False(mail.Headers.Contains(HeaderId.ListUnsubscribe));
    }

    [Fact]
    public async Task A_message_that_can_be_stopped_tells_the_mailbox_and_the_reader_how()
    {
        await using var server = new FakeSmtpServer();
        string token = new('t', 64);
        var stop = new EmailStop(new Uri($"https://diyarak.test/alerts/stop?t={token}"), new Uri($"https://diyarak.test/api/alerts/stop?t={token}"));

        await new SmtpEmailSender(Options(server.Port)).SendAsync(Recipient, new EmailMessage("subject", "text", Stop: stop));

        MimeMessage mail = Parse(Assert.Single(server.Messages));
        Assert.Equal($"<{stop.OneClick}>", mail.Headers[HeaderId.ListUnsubscribe]);
        Assert.Equal("List-Unsubscribe=One-Click", mail.Headers[HeaderId.ListUnsubscribePost]);
        Assert.Contains($"href=\"{stop.Page}\"", mail.HtmlBody, StringComparison.Ordinal);
        Assert.Contains(stop.Page.AbsoluteUri, mail.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_notice_keeps_its_paragraphs_and_its_link_and_no_markup_gets_in()
    {
        await using var server = new FakeSmtpServer();
        var notice = new EmailMessage("إعلانك", "أول <b>سطر</b>\nثاني سطر:", new Uri("https://diyarak.test/my?a=1&b=2"));

        await new SmtpEmailSender(Options(server.Port)).SendAsync(Recipient, notice);

        MimeMessage mail = Parse(Assert.Single(server.Messages));
        Assert.Equal("إعلانك", mail.Subject);
        Assert.Equal("أول <b>سطر</b>\n\nثاني سطر:\n\nhttps://diyarak.test/my?a=1&b=2\n", mail.TextBody!.ReplaceLineEndings("\n"));
        Assert.Contains("&lt;b&gt;", mail.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://diyarak.test/my?a=1&amp;b=2\"", mail.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AUTH", "535 5.7.8 wrong password", SmtpFailure.SignInRefused, true)]
    [InlineData("MAIL", "550 5.7.1 not your address", SmtpFailure.SenderRefused, true)]
    [InlineData("RCPT", "550 5.1.1 someone@example.test unknown", SmtpFailure.RecipientRefused, false)]
    [InlineData("RCPT", "550 5.7.1 relaying denied", SmtpFailure.SenderRefused, true)]
    [InlineData("RCPT", "550 no such user 5.7.1", SmtpFailure.RecipientRefused, false)]
    [InlineData("RCPT", "450 4.2.1 try later", SmtpFailure.MessageRefused, true)]
    [InlineData(".", "450-Requested mail action not taken: mailbox unavailable\r\n450 Mail send limit exceeded.", SmtpFailure.MessageRefused, true)]
    [InlineData("DATA", "554 5.7.0 too many messages", SmtpFailure.MessageRefused, false)]
    [InlineData(".", "554 5.7.1 looks like spam", SmtpFailure.MessageRefused, false)]
    public async Task A_refusal_says_where_it_stopped_and_logs_neither_address_nor_password(string command, string answer, SmtpFailure expected, bool mayPass)
    {
        await using var server = new FakeSmtpServer();
        server.Answers[command] = answer;
        var sender = new SmtpEmailSender(Options(server.Port));

        SmtpOutcome outcome = await sender.TryAsync(Recipient, SmtpEmailSender.CodeMessage("123456"));
        Assert.Equal(expected, outcome.Failure);
        Assert.Contains(answer[(answer.LastIndexOf('\n') + 5)..], outcome.Answer, StringComparison.Ordinal);
        Assert.Equal(mayPass, outcome.MayPass);

        OtpDeliveryException exception = await Assert.ThrowsAsync<OtpDeliveryException>(() => sender.SendAsync(Recipient, "123456"));
        Assert.Equal((expected == SmtpFailure.RecipientRefused, mayPass), (exception.RecipientRefused, exception.MayPass));
        foreach (string secret in new[] { Recipient.Value, Password, "123456" })
            Assert.DoesNotContain(secret, exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_server_that_takes_the_message_and_then_fails_has_the_message()
    {
        await using var server = new FakeSmtpServer();
        server.Answers["QUIT"] = "421 gone";

        Assert.Null((await new SmtpEmailSender(Options(server.Port)).TryAsync(Recipient, SmtpEmailSender.CodeMessage("123456"))).Failure);
    }

    [Theory]
    [InlineData(SmtpSecurity.StartTls, false)]
    [InlineData(SmtpSecurity.Tls, true)]
    public async Task Nothing_is_said_without_a_connection_that_can_be_trusted(SmtpSecurity security, bool selfSigned)
    {
        await using var server = new FakeSmtpServer { SelfSigned = selfSigned };

        SmtpOutcome outcome = await new SmtpEmailSender(Options(server.Port, security)).TryAsync(Recipient, SmtpEmailSender.CodeMessage("123456"));

        Assert.Equal(SmtpFailure.NotSecure, outcome.Failure);
        Assert.Empty(server.Messages);
        Assert.DoesNotContain(server.Commands, command => command.StartsWith("AUTH", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_server_that_does_not_answer_or_is_not_there_is_told_apart()
    {
        await using var silent = new FakeSmtpServer { Silent = true };
        using var closed = new TcpListener(IPAddress.Loopback, 0);
        closed.Start();
        int port = ((IPEndPoint)closed.LocalEndpoint).Port;
        closed.Stop();

        // None of them has the message.
        Assert.Equal(SmtpFailure.TimedOut, await FailureAsync(silent.Port, timeout: 1));
        // Windows takes two seconds to refuse a port that nobody listens on.
        Assert.Equal(SmtpFailure.NoConnection, await FailureAsync(port));
        Assert.Equal(SmtpFailure.HostNotFound, await FailureAsync(port, "missing.invalid"));

        static async Task<SmtpFailure?> FailureAsync(int port, string host = "127.0.0.1", int timeout = 20)
        {
            SmtpOutcome outcome = await new SmtpEmailSender(Options(port, host: host, timeout: timeout)).TryAsync(Recipient, SmtpEmailSender.CodeMessage("123456"));
            Assert.True(outcome.MayPass);
            return outcome.Failure;
        }
    }

    [Fact]
    public async Task A_server_that_falls_silent_after_the_message_may_have_it()
    {
        await using var server = new FakeSmtpServer { SilentAfterMessage = true };

        SmtpOutcome outcome = await new SmtpEmailSender(Options(server.Port, timeout: 1)).TryAsync(Recipient, SmtpEmailSender.CodeMessage("123456"));

        Assert.Equal((SmtpFailure.TimedOut, false), (outcome.Failure, outcome.MayPass));
        Assert.Single(server.Messages);
    }

    [Fact]
    public async Task A_caller_that_gives_up_is_not_told_of_a_failed_message()
    {
        await using var silent = new FakeSmtpServer { Silent = true };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new SmtpEmailSender(Options(silent.Port)).SendAsync(Recipient, "123456", cancellation.Token));
    }

    private static MimeMessage Parse(string message)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(message));
        return MimeMessage.Load(stream);
    }

    private static SmtpOptions Options(int port, SmtpSecurity security = SmtpSecurity.None, string host = "127.0.0.1", int timeout = 10) => new()
    {
        Host = host,
        Port = port,
        Security = security,
        Username = "no-reply@diyarak.test",
        Password = Password,
        From = "no-reply@diyarak.test",
        TimeoutSeconds = timeout,
    };
}
