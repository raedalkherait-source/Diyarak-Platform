using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Moderation;

public enum ModerationLogAction
{
    ListingSuspended = 1,
    ListingReinstated = 2,
    ListingReportsDismissed = 3,
    AgencyVerified = 4,
    AgencyRejected = 5,
    AgencyPackageAssigned = 6,
    AgencyPackageRevoked = 7,
    PaymentConfirmed = 8,
    PaymentRejected = 9,
    ReviewRemoved = 10,
    ListingKeptSuspended = 11,
    ReviewReportsDismissed = 12,
    ModeratorAdded = 13,
    ModeratorRemoved = 14,

    /// <summary>A listing waiting for review before publication was published (ADR-0108).</summary>
    ListingApproved = 15,

    /// <summary>A listing waiting for review before publication went back to Draft with a note (ADR-0108).</summary>
    ListingRejected = 16,

    ProjectSuspended = 17,
    ProjectReinstated = 18,
    ProjectReportsDismissed = 19,
    ProjectKeptSuspended = 20,
    ProjectApproved = 21,
    ProjectRejected = 22,

    ContractorSuspended = 23,
    ContractorKeptSuspended = 24,
    ContractorReinstated = 25,
    ContractorReportsDismissed = 26,

    AgencySuspended = 27,
    AgencyKeptSuspended = 28,
    AgencyReinstated = 29,
    AgencyReportsDismissed = 30,

    ContractorApproved = 31,
    ContractorRejected = 32,

    AgencyApproved = 33,

    ListingChangesAccepted = 34,

    SupportMessageClosed = 35,
    ProjectChangesAccepted = 36,
    ContractorChangesAccepted = 37,
    ReviewReplyRemoved = 38,

    /// <summary>An account is to open with another number (ADR-0270).</summary>
    AccountTransferStarted = 39,
    AccountTransferStopped = 40,

    /// <summary>A price is right although it is far from comparable ones (ADR-0272).</summary>
    UnusualPriceAccepted = 41,

    /// <summary>An account may publish nothing, and what it had published is down (ADR-0310).</summary>
    PublishingStopped = 42,
    PublishingAllowed = 43,

    /// <summary>An account with the number of a stopped one is somebody else (ADR-0311).</summary>
    PublishingNumberCleared = 44,
}

public enum ModerationLogSubject
{
    Listing = 1,
    Agency = 2,
    PaymentOrder = 3,
    Review = 4,

    /// <summary>A moderator added from the panel; the subject id is their user id (ADR-0107).</summary>
    Moderator = 5,

    /// <summary>An off-plan project (ADR-0191).</summary>
    Project = 6,
    Contractor = 7,

    /// <summary>A message from the contact page; it is gone once it is closed (ADR-0206).</summary>
    SupportMessage = 8,

    /// <summary>Somebody's account; the subject id is their user id (ADR-0270).</summary>
    Account = 9,
}

/// <summary>One moderator decision, recorded in the same transaction as the decision itself.</summary>
/// <param name="Id">The entry's identifier.</param>
/// <param name="OccurredAt">When the decision was made.</param>
/// <param name="ModeratorUserId">The moderator who made it.</param>
/// <param name="Action">What was decided.</param>
/// <param name="SubjectType">What kind of record the decision was about.</param>
/// <param name="SubjectId">The listing, agency, payment order or review.</param>
/// <param name="Note">The moderator's own note, such as a suspension or rejection reason.</param>
/// <param name="Details">
/// Facts recorded by the platform, as invariant <c>key=value</c> pairs separated by <c>; </c>, such
/// as the package quota or the payment amount; never free text from a user.
/// </param>
public sealed record ModerationLogEntry(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid ModeratorUserId,
    ModerationLogAction Action,
    ModerationLogSubject SubjectType,
    Guid SubjectId,
    string? Note,
    string? Details)
{
    /// <summary>Longest note kept; moderator notes are capped well below this elsewhere.</summary>
    public const int MaximumNoteLength = 1000;

    public const int MaximumDetailsLength = 500;
}

/// <param name="Entry">The recorded decision.</param>
/// <param name="ModeratorEmail">The moderator's email address, or null once their account is deleted.</param>
/// <param name="SubjectEmail">
/// For a <see cref="ModerationLogSubject.Moderator"/> or <see cref="ModerationLogSubject.Account"/> subject, their email address, or null
/// once their account is deleted. Read when listing, never stored in the entry.
/// </param>
public sealed record ModerationLogItem(
    ModerationLogEntry Entry,
    string? ModeratorEmail,
    string? SubjectEmail = null);

/// <param name="Items">Entries on this page, newest first.</param>
/// <param name="HasMore">Whether an older page exists.</param>
public sealed record ModerationLogPage(
    IReadOnlyList<ModerationLogItem> Items,
    bool HasMore);

/// <summary>Append-only record of moderator decisions.</summary>
public interface IModerationLog
{
    /// <summary>Saves the entry; inside a transaction it commits or rolls back with the decision.</summary>
    public Task AppendAsync(
        ModerationLogEntry entry,
        CancellationToken cancellationToken = default);

    /// <summary>Entries newest first.</summary>
    public Task<ModerationLogPage> ListAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>The latest entries about one listing, agency, payment order or review, newest first.</summary>
    public Task<IReadOnlyList<ModerationLogItem>> ListForSubjectAsync(
        ModerationLogSubject subjectType,
        Guid subjectId,
        int take,
        CancellationToken cancellationToken = default);
}

/// <summary>Builds log entries with a fresh id and truncated text, so a long note never fails a decision.</summary>
public static class ModerationLogEntries
{
    public static ModerationLogEntry Create(
        DateTimeOffset occurredAt,
        Guid moderatorUserId,
        ModerationLogAction action,
        ModerationLogSubject subjectType,
        Guid subjectId,
        string? note = null,
        string? details = null) =>
        new(
            Guid.NewGuid(),
            occurredAt,
            moderatorUserId,
            action,
            subjectType,
            subjectId,
            Truncate(string.IsNullOrWhiteSpace(note) ? null : note.Trim(), ModerationLogEntry.MaximumNoteLength),
            Truncate(details, ModerationLogEntry.MaximumDetailsLength));

    private static string? Truncate(string? value, int length) =>
        value is { Length: > 0 } text && text.Length > length ? text[..length] : value;
}

public static class ModerationLogErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation(
            "moderation.log.invalid_request",
            "The page must be between 1 and 200.");
}

/// <summary>Lists moderator decisions, newest first, for moderators.</summary>
public sealed class ListModerationLogUseCase(IModerationLog log)
{
    public const int PageSize = 50;

    public const int MaximumPage = 200;

    public async Task<Result<ModerationLogPage>> ExecuteAsync(
        int page,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > MaximumPage)
            return Result.Failure<ModerationLogPage>(ModerationLogErrors.InvalidRequest);

        return Result.Success(await log.ListAsync((page - 1) * PageSize, PageSize, cancellationToken));
    }
}
