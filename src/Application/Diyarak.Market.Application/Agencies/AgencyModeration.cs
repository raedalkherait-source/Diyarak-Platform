using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.Agencies;

/// <summary>
/// An agency as moderators see it: its owner's email address (null once the account is deleted) and
/// the active package that sets its listing quota, if any.
/// </summary>
public sealed record AgencyForModeration(Agency Agency, string? OwnerEmail, AgencyPackage? ActivePackage);

public sealed record AgencyForModerationPage(IReadOnlyList<AgencyForModeration> Items, bool HasMore);

public interface IAgencyModerationQuery
{
    /// <summary>
    /// Agencies ordered by name. With <paramref name="ownerEmail"/>, only the agency of that
    /// owner; otherwise, with <paramref name="nameContains"/>, names containing it in any letter case.
    /// </summary>
    public Task<AgencyForModerationPage> SearchAsync(
        string? nameContains,
        string? ownerEmail,
        DateTimeOffset now,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    public Task<AgencyForModeration?> FindAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default);
}

public static class AgencyModerationErrors
{
    public static readonly Error InvalidRequest =
        Error.Validation("moderation.agency.invalid_request", "The search or page is invalid.");

    public static readonly Error NotFound =
        Error.NotFound("moderation.agency.not_found", "The agency does not exist.");
}

/// <summary>Moderators find an agency by part of its name or by its owner's email address.</summary>
public sealed class SearchAgenciesForModerationUseCase(IAgencyModerationQuery query, TimeProvider timeProvider)
{
    public const int PageSize = 50;
    public const int MaximumPage = 200;
    public const int MaximumSearchLength = 100;

    public async Task<Result<AgencyForModerationPage>> ExecuteAsync(
        string? search,
        int page,
        CancellationToken cancellationToken = default)
    {
        string? text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (page is < 1 or > MaximumPage || text?.Length > MaximumSearchLength)
            return Result.Failure<AgencyForModerationPage>(AgencyModerationErrors.InvalidRequest);

        // An address finds its owner's agency, and no name has an address's form.
        string? email = EmailAddress.TryCreate(text, out EmailAddress? address) ? address.Value : null;
        string? name = email is null ? text : null;

        AgencyForModerationPage result = await query.SearchAsync(
            name, email, timeProvider.GetUtcNow(), (page - 1) * PageSize, PageSize, cancellationToken);
        return Result.Success(result);
    }
}

/// <summary>One agency with its owner's email and active package, for the moderation page.</summary>
public sealed class GetAgencyForModerationUseCase(IAgencyModerationQuery query, TimeProvider timeProvider)
{
    public async Task<Result<AgencyForModeration>> ExecuteAsync(Guid agencyId, CancellationToken cancellationToken = default)
    {
        AgencyForModeration? agency = agencyId == Guid.Empty
            ? null
            : await query.FindAsync(agencyId, timeProvider.GetUtcNow(), cancellationToken);
        return agency is null
            ? Result.Failure<AgencyForModeration>(AgencyModerationErrors.NotFound)
            : Result.Success(agency);
    }
}
