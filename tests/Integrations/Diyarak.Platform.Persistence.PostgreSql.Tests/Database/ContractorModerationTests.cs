using Diyarak.Market.Application;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class ContractorModerationTests(PostgreSqlDatabase database)
{
    private static readonly Guid Moderator = Guid.NewGuid();

    [PostgreSqlFact]
    public async Task A_reported_profile_is_taken_down_looked_at_again_and_published_again()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
        IContractorReportRepository reports = services.GetRequiredService<IContractorReportRepository>();
        IOwnerNoticeOutbox notices = services.GetRequiredService<IOwnerNoticeOutbox>();
        IPublisherPhoneLookup phones = services.GetRequiredService<IPublisherPhoneLookup>();
        var moderate = new ModerateContractorUseCase(
            contractors,
            reports,
            phones,
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            notices,
            TimeProvider.System);
        var report = new ReportContractorUseCase(contractors, reports, TimeProvider.System);
        var request = new RequestContractorReviewUseCase(contractors, phones, TimeProvider.System);
        Contractor profile = await AddPublishedAsync(contractors);
        Guid id = profile.Id, owner = profile.OwnerUserId;

        Assert.Equal(ContractorErrors.NotSuspended, (await request.ExecuteAsync(owner, id)).Error);
        Assert.True((await report.ExecuteAsync(id, ContractorReportReason.WrongPhone, "هذا رقمي")).IsSuccess);
        ContractorForModeration reported = Assert.Single(await FindAsync(ContractorModerationFilter.Reported));
        Assert.Equal((1, "هذا رقمي"), (reported.ReportCount, reported.LatestReports[0].Comment));

        Assert.Equal(ContractorModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Suspend, " ")).Error);
        Assert.True((await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Suspend, "الرقم لغيرك")).IsSuccess);
        Assert.Empty(await FindAsync(ContractorModerationFilter.Reported));
        Assert.Empty(await FindAsync(ContractorModerationFilter.Waiting));
        Assert.Equal(ContractorErrors.NotFound, (await report.ExecuteAsync(id, ContractorReportReason.Other, null)).Error);

        // Its owner can change it, but neither publish nor delete it.
        long version = (await contractors.FindByIdAsync(id))!.Version;
        Assert.True((await new UpdateContractorUseCase(contractors, phones, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System).ExecuteAsync(owner, id, version, new("اسم", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944000111"))).IsSuccess);
        Assert.Equal(ContractorErrors.Suspended, (await new ToggleContractorPublishUseCase(contractors, phones, new ContractorReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System).ExecuteAsync(owner, id, version + 1, true)).Error);
        Assert.Equal(ContractorErrors.Suspended, (await new DeleteContractorUseCase(contractors, new PhotoFileRemover(services.GetRequiredService<IPhotoFileDeletionStore>(), new ContractorPhotoTests.PhotoFiles())).ExecuteAsync(owner, id)).Error);
        Assert.Equal("الرقم لغيرك", (await contractors.FindByIdAsync(id))!.SuspensionReason);

        Assert.Equal(ContractorErrors.NotFound, (await request.ExecuteAsync(Guid.NewGuid(), id)).Error);

        // The new number is confirmed before anybody publishes it (ADR-0195).
        Assert.Equal(ContractorErrors.PhoneNotConfirmed, (await request.ExecuteAsync(owner, id)).Error);
        Assert.Equal(ContractorErrors.PhoneNotConfirmed, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Reinstate)).Error);
        Contractor corrected = (await contractors.FindByIdAsync(id))!;
        corrected.ConfirmPhone();
        Assert.True(await contractors.TrySaveAsync(corrected, corrected.Version));
        Assert.True((await contractors.FindByIdAsync(id))!.PhoneConfirmedByCode);
        Assert.True((await request.ExecuteAsync(owner, id)).IsSuccess);
        DateTimeOffset? asked = (await contractors.FindByIdAsync(id))!.ReviewRequestedAt;
        Assert.NotNull(asked);
        Assert.True((await request.ExecuteAsync(owner, id)).IsSuccess);
        Assert.Equal(asked, (await contractors.FindByIdAsync(id))!.ReviewRequestedAt);
        Assert.Single(await FindAsync(ContractorModerationFilter.Waiting));
        Assert.True((await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.KeepSuspended, "ما زال لغيرك")).IsSuccess);
        Assert.Empty(await FindAsync(ContractorModerationFilter.Waiting));
        Assert.Equal(OwnerNoticeKind.ContractorSuspended, await WaitingNoticeAsync());

        Assert.True((await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Reinstate)).IsSuccess);
        Assert.True((await contractors.FindByIdAsync(id))!.IsPublished);
        Assert.Null(await WaitingNoticeAsync());
        Assert.Equal(ContractorModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Reinstate)).Error);
        Assert.Equal(ContractorModerationErrors.NoOpenReports, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.DismissReports)).Error);

        IReadOnlyList<ModerationLogItem> log = await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Contractor, id, 10);
        Assert.Equal(
            [ModerationLogAction.ContractorReinstated, ModerationLogAction.ContractorKeptSuspended, ModerationLogAction.ContractorSuspended],
            log.Select(item => item.Entry.Action));

        async Task<ContractorForModeration[]> FindAsync(ContractorModerationFilter filter) =>
            [.. (await reports.ListAsync(filter, 0, 50)).Items.Where(item => item.Contractor.Id == id)];

        async Task<OwnerNoticeKind?> WaitingNoticeAsync() =>
            (await notices.ListWaitingAsync(1000)).SingleOrDefault(notice => notice.SubjectId == id)?.Kind;
    }

    [PostgreSqlFact]
    public async Task A_first_publication_waits_for_moderators()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
        IContractorReportRepository reports = services.GetRequiredService<IContractorReportRepository>();
        IOwnerNoticeOutbox notices = services.GetRequiredService<IOwnerNoticeOutbox>();
        IPublisherPhoneLookup phones = services.GetRequiredService<IPublisherPhoneLookup>();
        var moderate = new ModerateContractorUseCase(
            contractors, reports, phones, services.GetRequiredService<IMarketTransactionRunner>(), services.GetRequiredService<IModerationLog>(), notices, TimeProvider.System);
        var toggle = new ToggleContractorPublishUseCase(contractors, phones, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);
        Contractor profile = Contractor.Create(
            Guid.NewGuid(), Guid.NewGuid(), "ورشة جديدة", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944000222", DateTimeOffset.UtcNow);
        profile.ConfirmPhone();
        Assert.True(await contractors.TryAddAsync(profile));
        Guid id = profile.Id;

        Assert.Equal(ContractorModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Approve)).Error);
        Assert.True((await PublishAsync(true)).Value.IsAwaitingApproval);
        Assert.True(await IsListedAsync(ContractorModerationFilter.Pending));
        Assert.True(await IsListedAsync(ContractorModerationFilter.Waiting));
        Assert.False(await IsListedAsync(ContractorModerationFilter.Suspended));
        Assert.DoesNotContain((await services.GetRequiredService<IContractorDirectoryQuery>().ListAsync(null, null, [], 0, 1000)).Items, item => item.Contractor.Id == id);

        Assert.Equal(ContractorModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Reject, " ")).Error);
        Assert.True((await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Reject, "الاسم ليس لورشة")).IsSuccess);
        Contractor refused = (await contractors.FindByIdAsync(id))!;
        Assert.Equal(("الاسم ليس لورشة", false, false), (refused.RejectionReason, refused.IsAwaitingApproval, refused.WasPublished));
        Assert.False(await IsListedAsync(ContractorModerationFilter.Waiting));
        Assert.Equal(OwnerNoticeKind.ContractorRejected, await WaitingNoticeAsync());

        // Sent again, but its number is not confirmed any more: nobody can publish it with that number.
        Assert.Null((await PublishAsync(true)).Value.RejectionReason);
        Contractor waiting = (await contractors.FindByIdAsync(id))!;
        waiting.Update(waiting.Name, null, waiting.Governorate, null, waiting.Specialty, "+963944000333");
        Assert.True(await contractors.TrySaveAsync(waiting, waiting.Version));
        Assert.Equal(ContractorErrors.PhoneNotConfirmed, (await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Approve)).Error);
        waiting.ConfirmPhone();
        Assert.True(await contractors.TrySaveAsync(waiting, waiting.Version));
        Assert.True((await moderate.ExecuteAsync(id, Moderator, ContractorModerationAction.Approve)).IsSuccess);
        Assert.Equal(OwnerNoticeKind.ContractorApproved, await WaitingNoticeAsync());
        Assert.False(await IsListedAsync(ContractorModerationFilter.Pending));

        Assert.False((await PublishAsync(false)).Value.IsPublished);
        Assert.True((await PublishAsync(true)).Value.IsPublished);
        Assert.Equal(
            [ModerationLogAction.ContractorApproved, ModerationLogAction.ContractorRejected],
            (await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Contractor, id, 10)).Select(item => item.Entry.Action));

        async Task<Result<Contractor>> PublishAsync(bool publish) =>
            await toggle.ExecuteAsync(profile.OwnerUserId, id, (await contractors.FindByIdAsync(id))!.Version, publish);

        async Task<bool> IsListedAsync(ContractorModerationFilter filter) =>
            (await reports.ListAsync(filter, 0, 200)).Items.Any(item => item.Contractor.Id == id);

        async Task<OwnerNoticeKind?> WaitingNoticeAsync() =>
            (await notices.ListWaitingAsync(1000)).SingleOrDefault(notice => notice.SubjectId == id)?.Kind;
    }

    [PostgreSqlFact]
    public async Task Reports_and_notices_go_with_the_profile()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
        IContractorReportRepository reports = services.GetRequiredService<IContractorReportRepository>();
        IOwnerNoticeOutbox notices = services.GetRequiredService<IOwnerNoticeOutbox>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Contractor deleted = await AddPublishedAsync(contractors), erased = await AddPublishedAsync(contractors);
        await reports.AddAsync(new ContractorReport(Guid.NewGuid(), deleted.Id, ContractorReportReason.Other, null, now));
        await reports.AddAsync(new ContractorReport(Guid.NewGuid(), erased.Id, ContractorReportReason.Other, null, now));
        await notices.RecordAsync(erased.Id, OwnerNoticeKind.ContractorReinstated, now);
        Assert.Equal(1, await reports.CountRecentAsync(erased.Id, now.AddHours(-1)));

        Assert.NotNull(await contractors.TryDeleteAsync(deleted.Id, deleted.Version));
        Assert.Equal(AccountErasureStatus.Erased, (await services.GetRequiredService<IAccountErasureStore>().EraseAsync(erased.OwnerUserId)).Status);

        Assert.Equal(0, await reports.CountRecentAsync(deleted.Id, now.AddHours(-1)));
        Assert.Equal(0, await reports.CountRecentAsync(erased.Id, now.AddHours(-1)));
        Assert.DoesNotContain(await notices.ListWaitingAsync(1000), notice => notice.SubjectId == erased.Id);
    }

    private static async Task<Contractor> AddPublishedAsync(IContractorRepository contractors)
    {
        var profile = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", DateTimeOffset.UtcNow);
        profile.ConfirmPhone();
        profile.Publish();
        Assert.True(await contractors.TryAddAsync(profile));
        return profile;
    }
}
