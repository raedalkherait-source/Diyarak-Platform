using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class SessionDeviceTests
{
    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", SessionBrowser.Chrome, SessionPlatform.Windows)]
    [InlineData("Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36", SessionBrowser.Chrome, SessionPlatform.Android)]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_6 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.6 Mobile/15E148 Safari/604.1", SessionBrowser.Safari, SessionPlatform.Ios)]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_6 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0.6778.73 Mobile/15E148 Safari/604.1", SessionBrowser.Chrome, SessionPlatform.Ios)]
    [InlineData("Mozilla/5.0 (iPad; CPU OS 17_6 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) FxiOS/133.0 Mobile/15E148 Safari/605.1.15", SessionBrowser.Firefox, SessionPlatform.Ios)]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15", SessionBrowser.Safari, SessionPlatform.MacOS)]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0", SessionBrowser.Firefox, SessionPlatform.Linux)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0", SessionBrowser.Edge, SessionPlatform.Windows)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 OPR/116.0.0.0", SessionBrowser.Opera, SessionPlatform.Windows)]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SAMSUNG SM-S918B) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/26.0 Chrome/122.0.0.0 Mobile Safari/537.36", SessionBrowser.SamsungInternet, SessionPlatform.Android)]
    [InlineData("Mozilla/5.0 (X11; CrOS x86_64 14541.0.0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", SessionBrowser.Chrome, SessionPlatform.ChromeOS)]
    [InlineData("curl/8.5.0", SessionBrowser.Other, SessionPlatform.Other)]
    [InlineData("node", SessionBrowser.Other, SessionPlatform.Other)]
    public void The_browser_family_and_system_are_read_from_the_user_agent(string userAgent, SessionBrowser browser, SessionPlatform platform) =>
        Assert.Equal(new SessionDevice(browser, platform), SessionDevice.FromUserAgent(userAgent));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_user_agent_gives_no_device(string? userAgent) =>
        Assert.Null(SessionDevice.FromUserAgent(userAgent));

    [Fact]
    public void A_session_keeps_the_device_it_was_started_on()
    {
        var device = new SessionDevice(SessionBrowser.Chrome, SessionPlatform.Android);
        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "hash-1", now, device);

        Assert.Equal(UserSessionRefreshOutcome.Refreshed, session.Refresh(true, false, false, "hash-2", now.AddMinutes(15)));
        Assert.Equal(device, session.Device);
        Assert.Null(UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "hash", now).Device);
    }
}
