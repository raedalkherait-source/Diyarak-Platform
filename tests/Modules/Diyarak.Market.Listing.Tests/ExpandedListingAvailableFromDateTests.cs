using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingAvailableFromDateTests
{
    [Fact]
    public void ToString_formats_as_iso_date()
    {
        var date = new ListingAvailableFromDate(new DateOnly(2026, 3, 15));
        Assert.Equal("2026-03-15", date.ToString());
    }

    [Fact]
    public void Different_dates_are_not_equal()
    {
        var a = new ListingAvailableFromDate(new DateOnly(2026, 1, 1));
        var b = new ListingAvailableFromDate(new DateOnly(2026, 12, 31));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void MinValue_date_is_valid()
    {
        var date = new ListingAvailableFromDate(DateOnly.MinValue);
        Assert.Equal(DateOnly.MinValue, date.Value);
    }

    [Fact]
    public void ToString_pads_single_digit_month_and_day()
    {
        var date = new ListingAvailableFromDate(new DateOnly(2026, 1, 5));
        Assert.Equal("2026-01-05", date.ToString());
    }
}
