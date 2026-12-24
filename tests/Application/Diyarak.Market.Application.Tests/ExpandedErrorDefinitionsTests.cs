using System.Reflection;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Statistics;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedErrorDefinitionsTests
{
    private static IEnumerable<Error> AllErrors()
    {
        Type[] errorClasses =
        [
            typeof(CreateListingErrors),
            typeof(CreatePropertyErrors),
            typeof(GetListingErrors),
            typeof(GetPropertyErrors),
            typeof(UpdateListingErrors),
            typeof(UpdatePropertyErrors),
            typeof(PublishListingErrors),
            typeof(DeleteDraftListingErrors),
            typeof(ListOwnedListingsErrors),
            typeof(ListOwnedPropertiesErrors),
            typeof(ListPublishedListingsErrors),
            typeof(ListingPhotoErrors),
            typeof(GetListingContactErrors),
            typeof(ListingStatisticsErrors),
            typeof(ChangeListingStatusErrors),
        ];

        foreach (Type type in errorClasses)
        {
            foreach (PropertyInfo prop in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
            {
                if (prop.PropertyType == typeof(Error))
                    yield return (Error)prop.GetValue(null)!;
            }
        }
    }

    [Fact]
    public void All_error_codes_are_non_empty()
    {
        foreach (Error error in AllErrors())
            Assert.False(string.IsNullOrWhiteSpace(error.Code), $"Error has empty code: {error}");
    }

    [Fact]
    public void All_error_descriptions_are_non_empty()
    {
        foreach (Error error in AllErrors())
            Assert.False(string.IsNullOrWhiteSpace(error.Description), $"Error has empty description: {error}");
    }

    [Fact]
    public void All_error_types_are_defined()
    {
        foreach (Error error in AllErrors())
            Assert.True(Enum.IsDefined(error.Type), $"Error {error.Code} has undefined type {error.Type}");
    }

    [Fact]
    public void No_error_uses_none_type()
    {
        foreach (Error error in AllErrors())
            Assert.NotEqual(ErrorType.None, error.Type);
    }

    [Fact]
    public void All_error_codes_follow_dot_notation()
    {
        foreach (Error error in AllErrors())
            Assert.Contains('.', error.Code);
    }

    [Fact]
    public void All_error_codes_are_lowercase()
    {
        foreach (Error error in AllErrors())
            Assert.Equal(error.Code, error.Code.ToLowerInvariant());
    }

    [Fact]
    public void ListingPhotoErrors_has_12_errors()
    {
        int count = typeof(ListingPhotoErrors)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Count(p => p.PropertyType == typeof(Error));
        Assert.Equal(12, count);
    }

    [Fact]
    public void ListingPhotoErrors_InvalidIdentifier_is_validation()
    {
        Assert.Equal(ErrorType.Validation, ListingPhotoErrors.InvalidIdentifier.Type);
    }

    [Fact]
    public void ListingPhotoErrors_ListingNotFound_is_notfound()
    {
        Assert.Equal(ErrorType.NotFound, ListingPhotoErrors.ListingNotFound.Type);
    }

    [Fact]
    public void ListingPhotoErrors_LimitReached_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, ListingPhotoErrors.LimitReached.Type);
    }

    [Fact]
    public void ListingPhotoErrors_Empty_is_validation()
    {
        Assert.Equal(ErrorType.Validation, ListingPhotoErrors.Empty.Type);
    }

    [Fact]
    public void ListingPhotoErrors_TooLarge_is_validation()
    {
        Assert.Equal(ErrorType.Validation, ListingPhotoErrors.TooLarge.Type);
    }

    [Fact]
    public void ListingPhotoErrors_UnsupportedFormat_is_validation()
    {
        Assert.Equal(ErrorType.Validation, ListingPhotoErrors.UnsupportedFormat.Type);
    }

    [Fact]
    public void ListingPhotoErrors_InvalidOrder_is_validation()
    {
        Assert.Equal(ErrorType.Validation, ListingPhotoErrors.InvalidOrder.Type);
    }

    [Fact]
    public void ListingPhotoErrors_OrderOutdated_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, ListingPhotoErrors.OrderOutdated.Type);
    }

    [Fact]
    public void CreateListingErrors_PropertyNotFound_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, CreateListingErrors.PropertyNotFound.Type);
    }

    [Fact]
    public void UpdateListingErrors_ConcurrentModification_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, UpdateListingErrors.ConcurrentModification.Type);
    }

    [Fact]
    public void UpdateListingErrors_NoChanges_is_validation()
    {
        Assert.Equal(ErrorType.Validation, UpdateListingErrors.NoChanges.Type);
    }

    [Fact]
    public void PublishListingErrors_QuotaExceeded_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, PublishListingErrors.QuotaExceeded.Type);
    }

    [Fact]
    public void GetListingContactErrors_NotFound_is_notfound()
    {
        Assert.Equal(ErrorType.NotFound, GetListingContactErrors.NotFound.Type);
    }

    [Fact]
    public void DeleteDraftListingErrors_has_expected_types()
    {
        Assert.Equal(ErrorType.Validation, DeleteDraftListingErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, DeleteDraftListingErrors.NotFound.Type);
        Assert.Equal(ErrorType.Conflict, DeleteDraftListingErrors.NotDraft.Type);
    }

    [Fact]
    public void ChangeListingStatusErrors_has_validation_and_notfound()
    {
        Assert.Equal(ErrorType.Validation, ChangeListingStatusErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, ChangeListingStatusErrors.NotFound.Type);
        Assert.Equal(ErrorType.Conflict, ChangeListingStatusErrors.InvalidTransition.Type);
    }

    [Fact]
    public void Error_singletons_return_same_instance()
    {
        Assert.Same(ListingPhotoErrors.Empty, ListingPhotoErrors.Empty);
        Assert.Same(GetListingErrors.NotFound, GetListingErrors.NotFound);
        Assert.Same(CreatePropertyErrors.InvalidRequest, CreatePropertyErrors.InvalidRequest);
    }
}
