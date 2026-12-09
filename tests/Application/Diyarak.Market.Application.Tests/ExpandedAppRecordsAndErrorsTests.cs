using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedAppRecordsAndErrorsTests
{
    // --- AgencyErrors ---

    [Fact]
    public void AgencyErrors_InvalidRequest_is_validation()
    {
        Assert.Equal(ErrorType.Validation, AgencyErrors.InvalidRequest.Type);
        Assert.StartsWith("market.agency.", AgencyErrors.InvalidRequest.Code);
    }

    [Fact]
    public void AgencyErrors_NotFound_is_notfound()
    {
        Assert.Equal(ErrorType.NotFound, AgencyErrors.NotFound.Type);
    }

    [Fact]
    public void AgencyErrors_ConcurrentModification_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, AgencyErrors.ConcurrentModification.Type);
    }

    [Fact]
    public void AgencyErrors_InvalidTransition_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, AgencyErrors.InvalidTransition.Type);
    }

    [Fact]
    public void AgencyErrors_all_codes_unique()
    {
        var codes = new[]
        {
            AgencyErrors.InvalidRequest.Code,
            AgencyErrors.NotFound.Code,
            AgencyErrors.ConcurrentModification.Code,
            AgencyErrors.InvalidTransition.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    // --- SaveAgencyCommand ---

    [Fact]
    public void SaveAgencyCommand_record_equality()
    {
        var a = new SaveAgencyCommand("Test Agency", "Desc", "Damascus", "Damascus", 1L);
        var b = new SaveAgencyCommand("Test Agency", "Desc", "Damascus", "Damascus", 1L);
        Assert.Equal(a, b);
    }

    [Fact]
    public void SaveAgencyCommand_nullable_fields()
    {
        var cmd = new SaveAgencyCommand("Test", null, null, "Aleppo", null);
        Assert.Null(cmd.Description);
        Assert.Null(cmd.Governorate);
        Assert.Null(cmd.ExpectedVersion);
    }

    // --- ListingFavoriteErrors ---

    [Fact]
    public void ListingFavoriteErrors_MaximumFavorites_is_200()
    {
        Assert.Equal(200, ListingFavoriteErrors.MaximumFavorites);
    }

    [Fact]
    public void ListingFavoriteErrors_InvalidRequest_is_validation()
    {
        Assert.Equal(ErrorType.Validation, ListingFavoriteErrors.InvalidRequest.Type);
        Assert.StartsWith("market.favorite.", ListingFavoriteErrors.InvalidRequest.Code);
    }

    [Fact]
    public void ListingFavoriteErrors_NotFound_is_notfound()
    {
        Assert.Equal(ErrorType.NotFound, ListingFavoriteErrors.NotFound.Type);
    }

    [Fact]
    public void ListingFavoriteErrors_LimitReached_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, ListingFavoriteErrors.LimitReached.Type);
        Assert.Contains("200", ListingFavoriteErrors.LimitReached.Description);
    }

    [Fact]
    public void ListingFavoriteErrors_all_codes_unique()
    {
        var codes = new[]
        {
            ListingFavoriteErrors.InvalidRequest.Code,
            ListingFavoriteErrors.NotFound.Code,
            ListingFavoriteErrors.LimitReached.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    // --- GetListingContactErrors ---

    [Fact]
    public void GetListingContactErrors_NotFound_is_notfound()
    {
        Assert.Equal(ErrorType.NotFound, GetListingContactErrors.NotFound.Type);
        Assert.StartsWith("market.listing_contact.", GetListingContactErrors.NotFound.Code);
        Assert.False(string.IsNullOrWhiteSpace(GetListingContactErrors.NotFound.Description));
    }

    // --- ListingContactDetails ---

    [Fact]
    public void ListingContactDetails_record_equality()
    {
        Assert.True(PhoneNumber.TryCreate("+963912345678", out var phone));
        var a = new ListingContactDetails(phone!, true, false);
        var b = new ListingContactDetails(phone!, true, false);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ListingContactDetails_inequality_on_different_flags()
    {
        Assert.True(PhoneNumber.TryCreate("+963912345678", out var phone));
        var a = new ListingContactDetails(phone!, true, true);
        var b = new ListingContactDetails(phone!, false, true);
        Assert.NotEqual(a, b);
    }

    // --- CreatePropertyCommand ---

    [Fact]
    public void CreatePropertyCommand_defaults_are_null()
    {
        var address = new PropertyAddress(null, null, null, "Damascus", governorate: SyrianGovernorate.Damascus);
        var cmd = new CreatePropertyCommand(PropertyCategory.Apartment, address);
        Assert.Null(cmd.LivingArea);
        Assert.Null(cmd.UsableArea);
        Assert.Null(cmd.TotalRooms);
        Assert.Null(cmd.BedroomCount);
        Assert.Null(cmd.BathroomCount);
        Assert.Null(cmd.FurnishingQuality);
        Assert.Null(cmd.Features);
        Assert.Null(cmd.ConstructionYear);
        Assert.Null(cmd.LastModernizationYear);
        Assert.Null(cmd.CommercialSubtype);
        Assert.Null(cmd.SalesArea);
        Assert.Null(cmd.TotalArea);
        Assert.Null(cmd.ParkingSpaceCount);
        Assert.Null(cmd.LegalTitleType);
        Assert.Null(cmd.FinishingLevel);
        Assert.Null(cmd.FloorNumber);
        Assert.Null(cmd.BuildingFloorCount);
    }

    [Fact]
    public void CreatePropertyCommand_record_equality()
    {
        var address = new PropertyAddress(null, null, null, "Damascus", governorate: SyrianGovernorate.Damascus);
        var a = new CreatePropertyCommand(PropertyCategory.House, address, BedroomCount: 3);
        var b = new CreatePropertyCommand(PropertyCategory.House, address, BedroomCount: 3);
        Assert.Equal(a, b);
    }

    [Fact]
    public void CreatePropertyCommand_with_expression()
    {
        var address = new PropertyAddress(null, null, null, "Aleppo", governorate: SyrianGovernorate.Aleppo);
        var original = new CreatePropertyCommand(PropertyCategory.Apartment, address);
        var modified = original with { BedroomCount = 2 };
        Assert.Equal(2, modified.BedroomCount);
        Assert.Equal(PropertyCategory.Apartment, modified.Category);
    }

    // --- UpdatePropertyCommand ---

    [Fact]
    public void UpdatePropertyCommand_wraps_expected_version_and_replacement()
    {
        var address = new PropertyAddress(null, null, null, "Damascus", governorate: SyrianGovernorate.Damascus);
        var create = new CreatePropertyCommand(PropertyCategory.Apartment, address);
        var update = new UpdatePropertyCommand(5L, create);
        Assert.Equal(5L, update.ExpectedVersion);
        Assert.Same(create, update.Replacement);
    }

    [Fact]
    public void UpdatePropertyCommand_record_equality()
    {
        var address = new PropertyAddress(null, null, null, "Damascus", governorate: SyrianGovernorate.Damascus);
        var create = new CreatePropertyCommand(PropertyCategory.Apartment, address);
        var a = new UpdatePropertyCommand(1L, create);
        var b = new UpdatePropertyCommand(1L, create);
        Assert.Equal(a, b);
    }

    // --- FavoriteListingPage ---

    [Fact]
    public void FavoriteListingPage_has_expected_shape()
    {
        var page = new FavoriteListingPage(Array.Empty<PublishedListingProjection>(), 1, 20, false);
        Assert.Empty(page.Items);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.False(page.HasMore);
    }
}
