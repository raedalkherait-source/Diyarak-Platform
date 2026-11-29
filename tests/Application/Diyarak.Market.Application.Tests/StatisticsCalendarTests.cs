using Diyarak.Market.Application.Statistics;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class StatisticsCalendarTests
{
    [Fact]
    public void Today_returns_damascus_date()
    {
        // 2026-01-15 23:00 UTC = 2026-01-16 02:00 Damascus (UTC+3)
        var utc = new DateTimeOffset(2026, 1, 15, 23, 0, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2026, 1, 16), result);
    }

    [Fact]
    public void Today_same_day_when_before_midnight_damascus()
    {
        // 2026-06-10 20:00 UTC = 2026-06-10 23:00 Damascus
        var utc = new DateTimeOffset(2026, 6, 10, 20, 0, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2026, 6, 10), result);
    }

    [Fact]
    public void LocalHour_returns_damascus_hour()
    {
        // 2026-03-20 14:00 UTC = 2026-03-20 17:00 Damascus
        var utc = new DateTimeOffset(2026, 3, 20, 14, 0, 0, TimeSpan.Zero);
        Assert.Equal(17, StatisticsCalendar.LocalHour(utc));
    }

    [Fact]
    public void LocalHour_midnight_utc_is_3am_damascus()
    {
        var utc = new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(3, StatisticsCalendar.LocalHour(utc));
    }
}
