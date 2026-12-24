namespace Diyarak.Platform.Identity;

public enum SessionBrowser
{
    Other = 0,
    Chrome = 1,
    Safari = 2,
    Firefox = 3,
    Edge = 4,
    Opera = 5,
    SamsungInternet = 6,
}

public enum SessionPlatform
{
    Other = 0,
    Android = 1,
    Ios = 2,
    Windows = 3,
    MacOS = 4,
    Linux = 5,
    ChromeOS = 6,
}

/// <summary>
/// The browser family and operating system a session was signed in from, so its owner can tell
/// devices apart (ADR-0098). Only these two names are kept: never the User-Agent text, versions or
/// anything else that could single out a device.
/// </summary>
public sealed record SessionDevice(SessionBrowser Browser, SessionPlatform Platform)
{
    /// <returns><see langword="null"/> when the client sent no User-Agent.</returns>
    public static SessionDevice? FromUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return null;

        return new SessionDevice(BrowserOf(userAgent), PlatformOf(userAgent));
    }

    // Order matters: Edge, Opera and Samsung Internet also say Chrome, and Chrome also says Safari.
    private static SessionBrowser BrowserOf(string userAgent) =>
        Has(userAgent, "Edg/", "EdgA/", "EdgiOS/") ? SessionBrowser.Edge
        : Has(userAgent, "OPR/", "OPiOS/", "Opera") ? SessionBrowser.Opera
        : Has(userAgent, "SamsungBrowser/") ? SessionBrowser.SamsungInternet
        : Has(userAgent, "Firefox/", "FxiOS/") ? SessionBrowser.Firefox
        : Has(userAgent, "CriOS/", "Chrome/", "Chromium/") ? SessionBrowser.Chrome
        : Has(userAgent, "Safari/") && Has(userAgent, "Version/") ? SessionBrowser.Safari
        : SessionBrowser.Other;

    // Order matters: Android and ChromeOS also say Linux, and iPhones say "like Mac OS X".
    private static SessionPlatform PlatformOf(string userAgent) =>
        Has(userAgent, "Android") ? SessionPlatform.Android
        : Has(userAgent, "iPhone", "iPad", "iPod") ? SessionPlatform.Ios
        : Has(userAgent, "CrOS") ? SessionPlatform.ChromeOS
        : Has(userAgent, "Windows") ? SessionPlatform.Windows
        : Has(userAgent, "Macintosh", "Mac OS X") ? SessionPlatform.MacOS
        : Has(userAgent, "Linux") ? SessionPlatform.Linux
        : SessionPlatform.Other;

    private static bool Has(string userAgent, params string[] markers) =>
        markers.Any(marker => userAgent.Contains(marker, StringComparison.Ordinal));
}
