using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Moderation;

/// <summary>What owners changed on published projects and contractor profiles (ADR-0208).</summary>
public interface IProfileChangeStore
{
    /// <summary>Forgets the changes, unless something changed after that time. The version stays, so an owner who edits meanwhile is not disturbed.</summary>
    /// <returns>Whether there was something to forget.</returns>
    public Task<bool> ForgetAsync(ModerationLogSubject subject, Guid id, DateTimeOffset lastAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Notes new photos on a project that was published and is not taken down (ADR-0209). It becomes a new version, so that
    /// a save of its details at the same moment cannot undo the note.
    /// </summary>
    public Task NoteProjectPhotosAsync(Guid projectId, DateTimeOffset at, CancellationToken cancellationToken = default);

    /// <summary>The same for new photos on a contractor's profile (ADR-0215).</summary>
    public Task NoteContractorPhotosAsync(Guid contractorId, DateTimeOffset at, CancellationToken cancellationToken = default);

    public Task<bool> HasAnyAsync(ModerationLogSubject subject, Guid id, CancellationToken cancellationToken = default);
}

/// <summary>A moderator leaves a project or a contractor's profile as its owner changed it.</summary>
public sealed class AcceptProfileChangesUseCase(
    IProfileChangeStore store,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    /// <param name="subject">A project or a contractor.</param>
    /// <param name="id">Its id.</param>
    /// <param name="moderatorUserId">Who decides.</param>
    /// <param name="lastAt">The latest change that the moderator was shown.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result> ExecuteAsync(
        ModerationLogSubject subject,
        Guid id,
        Guid moderatorUserId,
        DateTimeOffset lastAt,
        CancellationToken cancellationToken = default)
    {
        if (subject is not (ModerationLogSubject.Project or ModerationLogSubject.Contractor) || id == Guid.Empty || moderatorUserId == Guid.Empty)
            return Result.Failure(ModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                if (!await store.ForgetAsync(subject, id, lastAt, token))
                {
                    // Another moderator was faster, or the owner changed something meanwhile.
                    return await store.HasAnyAsync(subject, id, token)
                        ? Result.Failure(subject == ModerationLogSubject.Project
                            ? OffPlanProjectErrors.ConcurrentModification
                            : ContractorErrors.ConcurrentModification)
                        : Result.Success();
                }

                ModerationLogAction action = subject == ModerationLogSubject.Project
                    ? ModerationLogAction.ProjectChangesAccepted
                    : ModerationLogAction.ContractorChangesAccepted;
                await log.AppendAsync(ModerationLogEntries.Create(timeProvider.GetUtcNow(), moderatorUserId, action, subject, id), token);
                return Result.Success();
            },
            cancellationToken);
    }
}
