using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedRemainingAppTypesTests
{
    // --- ModerationErrors ---

    [Fact]
    public void ModerationErrors_all_codes_unique()
    {
        var codes = new[]
        {
            ModerationErrors.InvalidRequest.Code,
            ModerationErrors.ListingNotFound.Code,
            ModerationErrors.InvalidTransition.Code,
            ModerationErrors.ConcurrentModification.Code,
            ModerationErrors.TooManyReports.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void ModerationErrors_types_are_correct()
    {
        Assert.Equal(ErrorType.Validation, ModerationErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, ModerationErrors.ListingNotFound.Type);
        Assert.Equal(ErrorType.Conflict, ModerationErrors.InvalidTransition.Type);
        Assert.Equal(ErrorType.Conflict, ModerationErrors.ConcurrentModification.Type);
        Assert.Equal(ErrorType.Conflict, ModerationErrors.TooManyReports.Type);
    }

    [Fact]
    public void ModerationErrors_codes_start_with_moderation_prefix()
    {
        Assert.StartsWith("market.moderation.", ModerationErrors.InvalidRequest.Code);
        Assert.StartsWith("market.moderation.", ModerationErrors.TooManyReports.Code);
    }

    // --- Moderation constants ---

    [Fact]
    public void ReportListingUseCase_MaximumReportsPerListingPerHour_is_20()
    {
        Assert.Equal(20, ReportListingUseCase.MaximumReportsPerListingPerHour);
    }

    [Fact]
    public void ListModerationQueueUseCase_MaximumReportsScanned_is_500()
    {
        Assert.Equal(500, ListModerationQueueUseCase.MaximumReportsScanned);
    }

    // --- ModerationAction ---

    [Fact]
    public void ModerationAction_has_six_members()
    {
        Assert.Equal(6, Enum.GetValues<ModerationAction>().Length);
    }

    [Theory]
    [InlineData(ModerationAction.Suspend, 1)]
    [InlineData(ModerationAction.Reinstate, 2)]
    [InlineData(ModerationAction.DismissReports, 3)]
    [InlineData(ModerationAction.KeepSuspended, 4)]
    [InlineData(ModerationAction.Approve, 5)]
    [InlineData(ModerationAction.Reject, 6)]
    public void ModerationAction_expected_values(ModerationAction action, int expected)
    {
        Assert.Equal(expected, (int)action);
    }

    // --- ReviewErrors ---

    [Fact]
    public void ReviewErrors_all_codes_unique()
    {
        var codes = new[]
        {
            ReviewErrors.InvalidRequest.Code,
            ReviewErrors.NotFound.Code,
            ReviewErrors.AlreadyReviewed.Code,
            ReviewErrors.CannotReviewOwnProfile.Code,
            ReviewErrors.SubjectNotFound.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void ReviewErrors_types_are_correct()
    {
        Assert.Equal(ErrorType.Validation, ReviewErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, ReviewErrors.NotFound.Type);
        Assert.Equal(ErrorType.Conflict, ReviewErrors.AlreadyReviewed.Type);
        Assert.Equal(ErrorType.Validation, ReviewErrors.CannotReviewOwnProfile.Type);
        Assert.Equal(ErrorType.NotFound, ReviewErrors.SubjectNotFound.Type);
    }

    // --- CreateReviewCommand ---

    [Fact]
    public void CreateReviewCommand_record_equality()
    {
        var id = Guid.NewGuid();
        var a = new CreateReviewCommand(id, ReviewSubjectType.Agency, 5, "Great");
        var b = new CreateReviewCommand(id, ReviewSubjectType.Agency, 5, "Great");
        Assert.Equal(a, b);
    }

    [Fact]
    public void CreateReviewCommand_nullable_comment()
    {
        var cmd = new CreateReviewCommand(Guid.NewGuid(), ReviewSubjectType.Contractor, 3, null);
        Assert.Null(cmd.Comment);
    }

    // --- SubjectRating ---

    [Fact]
    public void SubjectRating_record_equality()
    {
        var a = new SubjectRating(4.5, 10);
        var b = new SubjectRating(4.5, 10);
        Assert.Equal(a, b);
    }

    // --- ContractorErrors ---

    [Fact]
    public void ContractorErrors_all_codes_unique()
    {
        var codes = new[]
        {
            ContractorErrors.InvalidRequest.Code,
            ContractorErrors.NotFound.Code,
            ContractorErrors.AlreadyExists.Code,
            ContractorErrors.ConcurrentModification.Code,
            ContractorErrors.CannotDeletePublished.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void ContractorErrors_types_are_correct()
    {
        Assert.Equal(ErrorType.Validation, ContractorErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, ContractorErrors.NotFound.Type);
        Assert.Equal(ErrorType.Conflict, ContractorErrors.AlreadyExists.Type);
        Assert.Equal(ErrorType.Conflict, ContractorErrors.ConcurrentModification.Type);
        Assert.Equal(ErrorType.Validation, ContractorErrors.CannotDeletePublished.Type);
    }

    // --- SaveContractorCommand ---

    [Fact]
    public void SaveContractorCommand_record_equality()
    {
        var a = new SaveContractorCommand("Test", "Desc", "Damascus", "Mazzeh", ContractorSpecialty.Plumbing, "+963912345678");
        var b = new SaveContractorCommand("Test", "Desc", "Damascus", "Mazzeh", ContractorSpecialty.Plumbing, "+963912345678");
        Assert.Equal(a, b);
    }

    [Fact]
    public void SaveContractorCommand_nullable_fields()
    {
        var cmd = new SaveContractorCommand("Test", null, "Aleppo", null, ContractorSpecialty.Electrical, "+963912345678");
        Assert.Null(cmd.Description);
        Assert.Null(cmd.District);
    }

    // --- AgencyPackageErrors ---

    [Fact]
    public void AgencyPackageErrors_all_codes_unique()
    {
        var codes = new[]
        {
            AgencyPackageErrors.InvalidRequest.Code,
            AgencyPackageErrors.AgencyNotFound.Code,
            AgencyPackageErrors.PackageNotFound.Code,
            AgencyPackageErrors.AlreadyRevoked.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void AgencyPackageErrors_types_are_correct()
    {
        Assert.Equal(ErrorType.Validation, AgencyPackageErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, AgencyPackageErrors.AgencyNotFound.Type);
        Assert.Equal(ErrorType.NotFound, AgencyPackageErrors.PackageNotFound.Type);
        Assert.Equal(ErrorType.Conflict, AgencyPackageErrors.AlreadyRevoked.Type);
    }

    [Fact]
    public void AgencyPackageErrors_codes_start_with_agency_package_prefix()
    {
        Assert.StartsWith("market.agency_package.", AgencyPackageErrors.InvalidRequest.Code);
        Assert.StartsWith("market.agency_package.", AgencyPackageErrors.AlreadyRevoked.Code);
    }
}
