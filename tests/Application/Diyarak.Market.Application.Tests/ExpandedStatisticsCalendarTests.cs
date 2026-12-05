using Diyarak.Market.Application.Statistics;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedStatisticsCalendarTests
{
    [Fact]
    public void Today_converts_utc_midnight_to_damascus_3am_same_date()
    {
        var utc = new DateTimeOffset(2026, 7, 15, 0, 0, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2026, 7, 15), result);
    }

    [Fact]
    public void Today_utc_21_is_next_day_damascus()
    {
        var utc = new DateTimeOffset(2026, 1, 10, 21, 30, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2026, 1, 11), result);
    }

    [Fact]
    public void Today_utc_20_59_is_still_same_day()
    {
        var utc = new DateTimeOffset(2026, 1, 10, 20, 59, 59, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2026, 1, 10), result);
    }

    [Fact]
    public void Today_new_year_boundary()
    {
        var utc = new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2027, 1, 1), result);
    }

    [Fact]
    public void LocalHour_utc_0_is_3()
    {
        var utc = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(3, StatisticsCalendar.LocalHour(utc));
    }

    [Fact]
    public void LocalHour_utc_12_is_15()
    {
        var utc = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(15, StatisticsCalendar.LocalHour(utc));
    }

    [Fact]
    public void LocalHour_utc_21_is_0_next_day()
    {
        var utc = new DateTimeOffset(2026, 9, 1, 21, 0, 0, TimeSpan.Zero);
        Assert.Equal(0, StatisticsCalendar.LocalHour(utc));
    }

    [Fact]
    public void LocalHour_utc_23_is_2()
    {
        var utc = new DateTimeOffset(2026, 4, 10, 23, 0, 0, TimeSpan.Zero);
        Assert.Equal(2, StatisticsCalendar.LocalHour(utc));
    }

    [Fact]
    public void Today_accepts_non_utc_offset()
    {
        var est = new DateTimeOffset(2026, 8, 20, 18, 0, 0, TimeSpan.FromHours(-5));
        DateOnly result = StatisticsCalendar.Today(est);
        Assert.Equal(new DateOnly(2026, 8, 21), result);
    }

    [Fact]
    public void Today_february_28_leap_year_boundary()
    {
        var utc = new DateTimeOffset(2028, 2, 28, 21, 0, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2028, 2, 29), result);
    }

    [Fact]
    public void Today_february_28_non_leap_year()
    {
        var utc = new DateTimeOffset(2027, 2, 28, 21, 0, 0, TimeSpan.Zero);
        DateOnly result = StatisticsCalendar.Today(utc);
        Assert.Equal(new DateOnly(2027, 3, 1), result);
    }

    [Fact]
    public void ListingStatisticsErrors_minimum_days_is_7()
    {
        Assert.Equal(7, ListingStatisticsErrors.MinimumDays);
    }

    [Fact]
    public void ListingStatisticsErrors_maximum_days_is_90()
    {
        Assert.Equal(90, ListingStatisticsErrors.MaximumDays);
    }

    [Fact]
    public void ListingStatisticsErrors_InvalidRequest_is_validation_type()
    {
        Assert.Equal(Platform.BuildingBlocks.ErrorType.Validation, ListingStatisticsErrors.InvalidRequest.Type);
    }

    [Fact]
    public void ListingStatisticsErrors_NotFound_is_notfound_type()
    {
        Assert.Equal(Platform.BuildingBlocks.ErrorType.NotFound, ListingStatisticsErrors.NotFound.Type);
    }

    [Fact]
    public void ListingStatistic_View_is_1()
    {
        Assert.Equal(1, (int)ListingStatistic.View);
    }

    [Fact]
    public void ListingStatistic_ContactReveal_is_2()
    {
        Assert.Equal(2, (int)ListingStatistic.ContactReveal);
    }

    [Fact]
    public void ListingDailyStatistics_record_equality()
    {
        var a = new ListingDailyStatistics(new DateOnly(2026, 1, 1), 10, 5);
        var b = new ListingDailyStatistics(new DateOnly(2026, 1, 1), 10, 5);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ListingDailyStatistics_record_inequality()
    {
        var a = new ListingDailyStatistics(new DateOnly(2026, 1, 1), 10, 5);
        var b = new ListingDailyStatistics(new DateOnly(2026, 1, 1), 10, 6);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ListingStatisticsTotals_record_equality()
    {
        Guid id = Guid.NewGuid();
        var a = new ListingStatisticsTotals(id, 100, 20);
        var b = new ListingStatisticsTotals(id, 100, 20);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ListingStatisticsReport_record_fields()
    {
        Guid id = Guid.NewGuid();
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 7);
        ListingDailyStatistics[] days = [new(from, 1, 0)];
        var report = new ListingStatisticsReport(id, from, to, 1, 0, 3, days);
        Assert.Equal(id, report.ListingId);
        Assert.Equal(from, report.From);
        Assert.Equal(to, report.To);
        Assert.Equal(1, report.Views);
        Assert.Equal(0, report.ContactReveals);
        Assert.Equal(3, report.Favorites);
        Assert.Single(report.Days);
    }
}
