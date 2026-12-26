using Diyarak.Market.Application.BulkImport;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedBulkImportTypesTests
{
    [Fact]
    public void BulkImportRow_record_equality()
    {
        var a = new BulkImportRow("Apartment", "Damascus", "Damascus", "Mazzeh", "شقة للبيع",
            "Owner", "Sale", 50000m, "USD", false, true, true);
        var b = new BulkImportRow("Apartment", "Damascus", "Damascus", "Mazzeh", "شقة للبيع",
            "Owner", "Sale", 50000m, "USD", false, true, true);
        Assert.Equal(a, b);
    }

    [Fact]
    public void BulkImportRow_inequality_on_different_field()
    {
        var a = new BulkImportRow("Apartment", "Damascus", null, null, "Test",
            "Owner", "Sale", null, null, true, false, false);
        var b = new BulkImportRow("Villa", "Damascus", null, null, "Test",
            "Owner", "Sale", null, null, true, false, false);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void BulkImportRow_nullable_fields_can_be_null()
    {
        var row = new BulkImportRow("Apartment", "Aleppo", null, null, "Test",
            "Agent", "Rent", null, null, true, false, false);
        Assert.Null(row.Governorate);
        Assert.Null(row.District);
        Assert.Null(row.Price);
        Assert.Null(row.Currency);
    }

    [Fact]
    public void BulkImportResult_record_equality()
    {
        BulkImportProblem[] errorsA = [new(3, "price", null), new(7, "price", null)];
        BulkImportProblem[] errorsB = [new(3, "price", null), new(7, "price", null)];
        var a = new BulkImportResult(5, 2, errorsA, []);
        var b = new BulkImportResult(5, 2, errorsB, []);
        // Record equality on IReadOnlyList uses reference equality for the list
        Assert.Equal(a.Created, b.Created);
        Assert.Equal(a.Failed, b.Failed);
    }

    [Fact]
    public void BulkImportResult_errors_list_preserved()
    {
        BulkImportProblem[] errs = [new(1, "city", null), new(2, "price", "abc")];
        var result = new BulkImportResult(10, 2, errs, []);
        Assert.Equal(2, result.Problems.Count);
        Assert.Equal(errs[0], result.Problems[0]);
    }

    [Fact]
    public void MaximumRows_constant_is_200()
    {
        Assert.Equal(200, BulkImportListingsUseCase.MaximumRows);
    }

    [Fact]
    public void BulkImportErrors_InvalidRequest_is_validation()
    {
        Assert.Equal(ErrorType.Validation, BulkImportErrors.InvalidRequest.Type);
        Assert.StartsWith("market.import.", BulkImportErrors.InvalidRequest.Code);
    }

    [Fact]
    public void BulkImportErrors_NotAnAgency_is_validation()
    {
        Assert.Equal(ErrorType.Validation, BulkImportErrors.NotAnAgency.Type);
    }

    [Fact]
    public void BulkImportErrors_TooManyRows_is_validation()
    {
        Assert.Equal(ErrorType.Validation, BulkImportErrors.TooManyRows.Type);
    }

    [Fact]
    public void BulkImportErrors_all_codes_unique()
    {
        var codes = new[]
        {
            BulkImportErrors.InvalidRequest.Code,
            BulkImportErrors.NotAnAgency.Code,
            BulkImportErrors.TooManyRows.Code,
            BulkImportErrors.FileRequired.Code,
            BulkImportErrors.FileTooLarge.Code,
            BulkImportErrors.UnreadableFile.Code,
            BulkImportErrors.MissingColumns.Code,
            BulkImportErrors.UnclosedQuote.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void BulkImportErrors_all_descriptions_non_empty()
    {
        Assert.False(string.IsNullOrWhiteSpace(BulkImportErrors.InvalidRequest.Description));
        Assert.False(string.IsNullOrWhiteSpace(BulkImportErrors.NotAnAgency.Description));
        Assert.False(string.IsNullOrWhiteSpace(BulkImportErrors.TooManyRows.Description));
    }

    [Fact]
    public void OwnedListingPage_record_has_expected_shape()
    {
        var page = new OwnedListingPage(Array.Empty<Diyarak.Market.Listing.Listing>(), 1, 20, false, 0, new Dictionary<Diyarak.Market.Listing.ListingStatus, int>(), new Dictionary<Diyarak.Market.Listing.ListingStatus, int>());
        Assert.Empty(page.Items);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.False(page.HasMore);
    }

    [Fact]
    public void OwnedPropertyPage_record_has_expected_shape()
    {
        var page = new OwnedPropertyPage(Array.Empty<Diyarak.Market.Property.Property>(), 2, 10, true);
        Assert.Empty(page.Items);
        Assert.Equal(2, page.Page);
        Assert.Equal(10, page.PageSize);
        Assert.True(page.HasMore);
    }
}
