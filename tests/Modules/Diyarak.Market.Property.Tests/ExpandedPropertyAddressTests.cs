using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Property.Tests;

public sealed class ExpandedPropertyAddressTests
{
    [Fact]
    public void Minimal_address_only_city()
    {
        var address = new PropertyAddress(null, null, null, "حلب");
        Assert.Equal("حلب", address.City);
        Assert.Null(address.Street);
        Assert.Null(address.HouseNumber);
        Assert.Null(address.PostalCode);
        Assert.Null(address.Location);
        Assert.Null(address.Governorate);
        Assert.Null(address.District);
    }

    [Fact]
    public void Full_address_with_all_fields()
    {
        var location = new GeoCoordinate(33.5138, 36.2765);
        var address = new PropertyAddress(
            "شارع بغداد", "15", "10100", "دمشق",
            location, SyrianGovernorate.Damascus, "الميدان");

        Assert.Equal("شارع بغداد", address.Street);
        Assert.Equal("15", address.HouseNumber);
        Assert.Equal("10100", address.PostalCode);
        Assert.Equal("دمشق", address.City);
        Assert.Equal(location, address.Location);
        Assert.Equal(SyrianGovernorate.Damascus, address.Governorate);
        Assert.Equal("الميدان", address.District);
    }

    [Fact]
    public void Addresses_with_different_location_are_not_equal()
    {
        var a = new PropertyAddress(null, null, null, "Damascus",
            location: new GeoCoordinate(33.5, 36.3));
        var b = new PropertyAddress(null, null, null, "Damascus",
            location: new GeoCoordinate(34.0, 36.3));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Addresses_with_and_without_location_are_not_equal()
    {
        var a = new PropertyAddress(null, null, null, "Damascus",
            location: new GeoCoordinate(33.5, 36.3));
        var b = new PropertyAddress(null, null, null, "Damascus");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Addresses_with_different_governorate_are_not_equal()
    {
        var a = new PropertyAddress(null, null, null, "City",
            governorate: SyrianGovernorate.Damascus);
        var b = new PropertyAddress(null, null, null, "City",
            governorate: SyrianGovernorate.Aleppo);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Null_governorate_is_accepted()
    {
        var address = new PropertyAddress(null, null, null, "City", governorate: null);
        Assert.Null(address.Governorate);
    }
}
