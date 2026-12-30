using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Messaging.Smtp.Tests;

public sealed class SendingAllowanceTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Alerts_stop_first_then_notices_and_a_day_later_there_is_room_again()
    {
        var allowance = new SendingAllowance(10, _time);
        Assert.Equal((5, 7), (allowance.RoomForAlerts, allowance.RoomForNotices));

        Send(allowance, 5);
        _time.Advance(TimeSpan.FromHours(1));
        Send(allowance, 3);
        Assert.Equal((8, 0, 0), (allowance.Sent, allowance.RoomForAlerts, allowance.RoomForNotices));

        _time.Advance(TimeSpan.FromHours(23));
        Assert.Equal((3, 2, 4), (allowance.Sent, allowance.RoomForAlerts, allowance.RoomForNotices));
    }

    [Fact]
    public void Without_a_known_limit_nothing_waits()
    {
        var allowance = new SendingAllowance(0, _time);
        Send(allowance, 1000);
        Assert.Equal((0, int.MaxValue, int.MaxValue), (allowance.Sent, allowance.RoomForAlerts, allowance.RoomForNotices));
    }

    [Fact]
    public async Task Only_messages_that_the_server_took_count()
    {
        await using var server = new FakeSmtpServer();
        var allowance = new SendingAllowance(10, _time);
        var sender = new SmtpEmailSender(
            new SmtpOptions { Host = "127.0.0.1", Port = server.Port, Security = SmtpSecurity.None, Username = "u", Password = "p", From = "no-reply@diyarak.test" }, allowance);
        var recipient = Domain.Primitives.EmailAddress.Create("name@example.test");

        await sender.SendAsync(recipient, "123456");
        server.Answers["RCPT"] = "550 5.1.1 no such mailbox";
        await sender.TryAsync(recipient, SmtpEmailSender.CodeMessage("123456"));

        Assert.Equal(1, allowance.Sent);
    }

    private static void Send(SendingAllowance allowance, int times)
    {
        for (int time = 0; time < times; time++)
            allowance.Record();
    }
}
