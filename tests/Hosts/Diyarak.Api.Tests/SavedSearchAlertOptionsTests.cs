using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Platform.Messaging.Smtp;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SavedSearchAlertOptionsTests
{
    private static SavedSearchAlertOptions Valid(
        int windowStart = 10,
        int windowEnd = 20,
        int interval = 60,
        int maxUsers = 200,
        Uri? portalUrl = null) => new()
        {
            Enabled = true,
            WindowStartHour = windowStart,
            WindowEndHour = windowEnd,
            IntervalMinutes = interval,
            MaximumUsersPerRun = maxUsers,
            PortalUrl = portalUrl ?? new Uri("https://diyarak.app"),
        };

    [Fact]
    public void Validate_passes_for_valid_enabled_options()
    {
        Valid().Validate();
    }

    [Fact]
    public void Validate_passes_when_disabled()
    {
        new SavedSearchAlertOptions { Enabled = false }.Validate();
    }

    [Theory]
    [InlineData(-1, 20)]
    [InlineData(24, 24)]
    [InlineData(20, 10)]
    [InlineData(10, 10)]
    [InlineData(10, 25)]
    public void Validate_rejects_invalid_window(int start, int end)
    {
        Assert.Throws<InvalidOperationException>(() =>
            Valid(windowStart: start, windowEnd: end).Validate());
    }

    [Theory]
    [InlineData(4)]
    [InlineData(1441)]
    public void Validate_rejects_invalid_interval(int minutes)
    {
        Assert.Throws<InvalidOperationException>(() =>
            Valid(interval: minutes).Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10001)]
    public void Validate_rejects_invalid_max_users(int max)
    {
        Assert.Throws<InvalidOperationException>(() =>
            Valid(maxUsers: max).Validate());
    }

    [Fact]
    public void Validate_rejects_null_portal_url()
    {
        var options = new SavedSearchAlertOptions
        {
            Enabled = true,
            WindowStartHour = 10,
            WindowEndHour = 20,
            IntervalMinutes = 60,
            MaximumUsersPerRun = 200,
            PortalUrl = null,
        };
        Assert.Throws<InvalidOperationException>(() => options.Validate());
    }

    [Fact]
    public void Validate_rejects_relative_portal_url()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Valid(portalUrl: new Uri("/relative", UriKind.Relative)).Validate());
    }

    [Fact]
    public void Message_contains_count_and_portal_link()
    {
        EmailMessage message = Valid().Message(5, "token");

        Assert.Contains("5", message.Subject, StringComparison.Ordinal);
        Assert.Equal("https://diyarak.app/my/searches", message.Link?.AbsoluteUri);
        Assert.Equal("https://diyarak.app/alerts/stop?t=token", message.Stop?.Page.AbsoluteUri);
        Assert.Equal("https://diyarak.app/api/alerts/stop?t=token", message.Stop?.OneClick.AbsoluteUri);
    }

    [Theory]
    [InlineData(1, "إعلان جديد واحد يطابق عمليات بحثك المحفوظة")]
    [InlineData(2, "إعلانان جديدان يطابقان عمليات بحثك المحفوظة")]
    [InlineData(3, "3 إعلانات جديدة تطابق عمليات بحثك المحفوظة")]
    [InlineData(10, "10 إعلانات جديدة تطابق عمليات بحثك المحفوظة")]
    [InlineData(11, "11 إعلاناً جديداً يطابق عمليات بحثك المحفوظة")]
    [InlineData(98, "98 إعلاناً جديداً يطابق عمليات بحثك المحفوظة")]
    [InlineData(99, "+99 إعلاناً جديداً يطابق عمليات بحثك المحفوظة")]
    public void Message_uses_the_arabic_form_for_each_count(int count, string firstLine)
    {
        Assert.Equal(firstLine, Valid().Message(count, "token").Subject);
    }

    [Fact]
    public void Message_caps_at_99_plus()
    {
        Assert.Contains("+99", Valid().Message(99, "token").Subject);
    }

    [Fact]
    public void Message_below_cap_shows_exact_count()
    {
        string message = Valid().Message(50, "token").Subject;
        Assert.Contains("50", message);
        Assert.DoesNotContain("+99", message);
    }

    [Fact]
    public void Defaults_are_sensible()
    {
        var options = new SavedSearchAlertOptions();
        Assert.Equal(10, options.WindowStartHour);
        Assert.Equal(20, options.WindowEndHour);
        Assert.Equal(60, options.IntervalMinutes);
        Assert.Equal(200, options.MaximumUsersPerRun);
        Assert.False(options.Enabled);
    }
}
