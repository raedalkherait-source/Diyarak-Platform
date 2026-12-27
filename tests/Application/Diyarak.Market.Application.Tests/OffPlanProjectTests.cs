using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class OffPlanProjectTests
{
    private static readonly Guid AgencyId = Guid.NewGuid();
    private static readonly Guid OwnerUserId = Guid.NewGuid();
    private static readonly Agency TestAgency = Agency.Create(AgencyId, OwnerUserId, "مكتب النور", null, "Damascus", "دمشق");

    private static readonly ProjectReviewPolicy NoReview = new(ReviewBeforePublicationMode.Off);

    private static SaveOffPlanProjectCommand ValidCommand() => new(
        "برج السلام",
        "مشروع سكني فاخر",
        "Damascus",
        "المزة",
        ConstructionStatus.UnderConstruction,
        50,
        80_000m,
        200_000m,
        new DateOnly(2028, 6, 1));

    [Fact]
    public async Task Create_succeeds_for_agency_owner()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);

        Result<OffPlanProject> result = await useCase.ExecuteAsync(OwnerUserId, ValidCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal("برج السلام", result.Value.Name);
        Assert.Equal(AgencyId, result.Value.AgencyId);
        Assert.False(result.Value.IsPublished);
        Assert.Single(projects.Items);
    }

    [Theory]
    [InlineData("constructor")]
    [InlineData("aleppo")]
    [InlineData("3")]
    [InlineData("Damascus, Aleppo")]
    [InlineData("")]
    public async Task Only_known_governorates_are_accepted(string governorate)
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var create = new CreateOffPlanProjectUseCase(agencies, projects, new FakeTimeProvider(DateTimeOffset.UtcNow));

        Assert.Equal(OffPlanProjectErrors.InvalidRequest, (await create.ExecuteAsync(OwnerUserId, ValidCommand() with { Governorate = governorate })).Error);

        OffPlanProject created = (await create.ExecuteAsync(OwnerUserId, ValidCommand())).Value;
        Assert.Equal(
            OffPlanProjectErrors.InvalidRequest,
            (await new UpdateOffPlanProjectUseCase(agencies, projects, new ProjectReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System).ExecuteAsync(OwnerUserId, created.Id, created.Version, ValidCommand() with { Governorate = governorate })).Error);
    }

    [Fact]
    public async Task Create_fails_for_non_agency_user()
    {
        var agencies = new InMemoryAgencyRepo([]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);

        Result<OffPlanProject> result = await useCase.ExecuteAsync(Guid.NewGuid(), ValidCommand());

        Assert.True(result.IsFailure);
        Assert.Equal("market.offplan.not_an_agency", result.Error.Code);
    }

    [Fact]
    public async Task Publish_and_unpublish_work()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);
        var publishUseCase = new PublishOffPlanProjectUseCase(agencies, projects, NoReview, TimeProvider.System);

        Result<OffPlanProject> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        Assert.True(created.IsSuccess);

        Result<OffPlanProject> published = await publishUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, true);
        Assert.True(published.IsSuccess);
        Assert.True(projects.Items.Single().IsPublished);

        Result<OffPlanProject> unpublished = await publishUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 2, false);
        Assert.True(unpublished.IsSuccess);
        Assert.False(projects.Items.Single().IsPublished);
    }

    [Fact]
    public async Task Delete_fails_when_published()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);
        var publishUseCase = new PublishOffPlanProjectUseCase(agencies, projects, NoReview, TimeProvider.System);
        var deleteUseCase = new DeleteOffPlanProjectUseCase(agencies, projects, new StubMarketTransactionRunner(), new PhotoFileRemover(new InMemoryPhotoFileDeletions(), new NoPhotoFiles()));

        Result<OffPlanProject> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        await publishUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, true);

        Result deleteResult = await deleteUseCase.ExecuteAsync(OwnerUserId, created.Value.Id);
        Assert.True(deleteResult.IsFailure);
    }

    [Fact]
    public async Task A_suspended_project_cannot_be_deleted_and_its_agency_asks_for_another_look_once()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        OffPlanProject project = (await new CreateOffPlanProjectUseCase(agencies, projects, clock).ExecuteAsync(OwnerUserId, ValidCommand())).Value;
        var request = new RequestProjectReviewUseCase(agencies, projects, clock);
        project.Publish();

        Assert.Equal(OffPlanProjectErrors.InvalidTransition, (await request.ExecuteAsync(OwnerUserId, project.Id)).Error);
        project.Suspend("سبب");
        Assert.Equal(OffPlanProjectErrors.Suspended, (await new DeleteOffPlanProjectUseCase(agencies, projects, new StubMarketTransactionRunner(), new PhotoFileRemover(new InMemoryPhotoFileDeletions(), new NoPhotoFiles())).ExecuteAsync(OwnerUserId, project.Id)).Error);
        Assert.Equal(OffPlanProjectErrors.NotAnAgency, (await request.ExecuteAsync(Guid.NewGuid(), project.Id)).Error);
        Assert.Equal(OffPlanProjectErrors.NotFound, (await request.ExecuteAsync(OwnerUserId, Guid.NewGuid())).Error);

        DateTimeOffset asked = clock.GetUtcNow();
        Assert.True((await request.ExecuteAsync(OwnerUserId, project.Id)).IsSuccess);
        clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await request.ExecuteAsync(OwnerUserId, project.Id)).IsSuccess);
        OffPlanProject waiting = Assert.Single(projects.Items);
        Assert.Equal(asked, waiting.ReviewRequestedAt);

        waiting.KeepSuspended("ما زال ناقصاً");
        Assert.Equal(("ما زال ناقصاً", null, false), (waiting.SuspensionReason, waiting.ReviewRequestedAt, waiting.IsPublished));
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.Off, false, "", false)]
    [InlineData(ReviewBeforePublicationMode.Off, false, "suspended", false)]
    [InlineData(ReviewBeforePublicationMode.All, true, "published", true)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, false, "", true)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, false, "draft", true)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, false, "published", false)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, true, "", false)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, true, "suspended", true)]
    public void The_setting_the_agency_and_its_other_projects_decide_about_review(ReviewBeforePublicationMode mode, bool verified, string other, bool expected)
    {
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Damascus", "دمشق");
        if (verified)
        {
            agency.RequestVerification("12345");
            agency.Verify(DateTimeOffset.UtcNow);
        }

        OffPlanProject project = NewProject();
        List<OffPlanProject> all = [project];
        if (other.Length > 0)
        {
            OffPlanProject second = NewProject();
            all.Add(second);
            if (other != "draft")
                second.Publish();
            if (other == "suspended")
                second.Suspend("سبب");
        }

        var policy = new ProjectReviewPolicy(mode);
        Assert.Equal(expected, policy.RequiresReview(agency, project, all));

        // Only the first publication waits.
        project.Publish();
        project.Unpublish();
        Assert.False(policy.RequiresReview(agency, project, all));
    }

    [Fact]
    public async Task A_draft_waits_for_moderators_and_its_agency_can_take_it_back()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        OffPlanProject project = NewProject();
        projects.Items.Add(project);
        var review = new ProjectReviewPolicy(ReviewBeforePublicationMode.All);
        var publish = new PublishOffPlanProjectUseCase(agencies, projects, review, TimeProvider.System);

        Assert.True(Assert.Single((await new ListMyOffPlanProjectsUseCase(agencies, projects, review, new NoProjectPhotos()).ExecuteAsync(OwnerUserId)).Value).NeedsReview);
        Assert.True((await publish.ExecuteAsync(OwnerUserId, project.Id, 1, true)).IsSuccess);
        Assert.Equal((false, true), (projects.Items[0].IsPublished, projects.Items[0].IsAwaitingApproval));
        Assert.Equal(OffPlanProjectErrors.InvalidTransition, (await publish.ExecuteAsync(OwnerUserId, project.Id, 2, true)).Error);
        Assert.True((await publish.ExecuteAsync(OwnerUserId, project.Id, 2, false)).IsSuccess);
        Assert.Equal((false, false), (projects.Items[0].IsPublished, projects.Items[0].IsAwaitingApproval));
    }

    private static OffPlanProject NewProject() =>
        OffPlanProject.Create(Guid.NewGuid(), AgencyId, "مشروع", null, "Damascus", "المزة", ConstructionStatus.Planned, 5, null, null, null, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Delete_succeeds_when_unpublished()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);
        var deleteUseCase = new DeleteOffPlanProjectUseCase(agencies, projects, new StubMarketTransactionRunner(), new PhotoFileRemover(new InMemoryPhotoFileDeletions(), new NoPhotoFiles()));

        Result<OffPlanProject> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        Result deleteResult = await deleteUseCase.ExecuteAsync(OwnerUserId, created.Value.Id);

        Assert.True(deleteResult.IsSuccess);
        Assert.Empty(projects.Items);
    }

    [Fact]
    public async Task Update_changes_details()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);
        var updateUseCase = new UpdateOffPlanProjectUseCase(agencies, projects, new ProjectReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);

        Result<OffPlanProject> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        var updateCmd = new SaveOffPlanProjectCommand(
            "برج النور",
            null,
            "Aleppo",
            "الجميلية",
            ConstructionStatus.NearCompletion,
            100,
            null,
            null,
            null);

        Result<OffPlanProject> updated = await updateUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, updateCmd);

        Assert.True(updated.IsSuccess);
        Assert.Equal("برج النور", updated.Value.Name);
        Assert.Equal("Aleppo", updated.Value.Governorate);
        Assert.Equal(100, updated.Value.TotalUnits);
    }

    [Fact]
    public async Task List_mine_returns_only_own_projects()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateOffPlanProjectUseCase(agencies, projects, clock);
        var listUseCase = new ListMyOffPlanProjectsUseCase(agencies, projects, NoReview, new NoProjectPhotos());

        await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand() with { Name = "برج الأمل" });

        Result<IReadOnlyList<MyOffPlanProject>> result = await listUseCase.ExecuteAsync(OwnerUserId);
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public async Task The_number_is_shown_only_while_the_project_is_published()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        OffPlanProject project = (await new CreateOffPlanProjectUseCase(agencies, projects, new FakeTimeProvider(DateTimeOffset.UtcNow))
            .ExecuteAsync(OwnerUserId, ValidCommand())).Value;
        var publish = new PublishOffPlanProjectUseCase(agencies, projects, NoReview, TimeProvider.System);
        var contact = new GetOffPlanProjectContactUseCase(new GetPublicOffPlanProjectUseCase(projects, agencies, new NoProjectPhotos()), new Phones(OwnerUserId));

        Assert.Equal(OffPlanProjectErrors.NotFound, (await contact.ExecuteAsync(project.Id)).Error);

        await publish.ExecuteAsync(OwnerUserId, project.Id, 1, true);
        Assert.Equal("+963912345678", (await contact.ExecuteAsync(project.Id)).Value.Value);

        await publish.ExecuteAsync(OwnerUserId, project.Id, 2, false);
        Assert.Equal(OffPlanProjectErrors.NotFound, (await contact.ExecuteAsync(project.Id)).Error);
    }

    [Fact]
    public async Task A_project_without_a_verified_number_or_that_does_not_exist_has_no_contact()
    {
        var agencies = new InMemoryAgencyRepo([TestAgency]);
        var projects = new InMemoryProjectRepo();
        OffPlanProject project = (await new CreateOffPlanProjectUseCase(agencies, projects, new FakeTimeProvider(DateTimeOffset.UtcNow))
            .ExecuteAsync(OwnerUserId, ValidCommand())).Value;
        await new PublishOffPlanProjectUseCase(agencies, projects, NoReview, TimeProvider.System).ExecuteAsync(OwnerUserId, project.Id, 1, true);
        var contact = new GetOffPlanProjectContactUseCase(new GetPublicOffPlanProjectUseCase(projects, agencies, new NoProjectPhotos()), new Phones(Guid.NewGuid()));

        Assert.Equal(OffPlanProjectErrors.NotFound, (await contact.ExecuteAsync(project.Id)).Error);
        Assert.Equal(OffPlanProjectErrors.NotFound, (await contact.ExecuteAsync(Guid.NewGuid())).Error);
        Assert.Equal(OffPlanProjectErrors.NotFound, (await contact.ExecuteAsync(Guid.Empty)).Error);
    }

    [Fact]
    public void Domain_entity_validates_price_range()
    {
        Assert.Throws<ArgumentException>(() =>
            OffPlanProject.Create(
                Guid.NewGuid(), AgencyId, "Test", null, "Damascus", "Center",
                ConstructionStatus.Planned, 10,
                200_000m, 100_000m, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Domain_entity_validates_name_length()
    {
        Assert.Throws<ArgumentException>(() =>
            OffPlanProject.Create(
                Guid.NewGuid(), AgencyId, "ab", null, "Damascus", "Center",
                ConstructionStatus.Planned, 10,
                null, null, null, DateTimeOffset.UtcNow));
    }


    private sealed class Phones(Guid owner) : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(userId == owner ? PhoneNumber.Create("+963912345678") : null);
    }

    private sealed class InMemoryAgencyRepo(List<Agency> agencies) : IAgencyRepository
    {
        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken ct = default) =>
            Task.FromResult(agencies.Find(a => a.Id == agencyId));
        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult(agencies.Find(a => a.OwnerUserId == ownerUserId));
        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(agencies.Where(a => ids.Contains(a.OwnerUserId)).ToDictionary(a => a.OwnerUserId));
        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(agencies.Where(a => ids.Contains(a.Id)).ToDictionary(a => a.Id));
        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([]);
        public Task<bool> TryAddAsync(Agency agency, CancellationToken ct = default) { agencies.Add(agency); return Task.FromResult(true); }
        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken ct = default) => Task.FromResult(true);
    }

    internal sealed class InMemoryProjectRepo : IOffPlanProjectRepository
    {
        public List<OffPlanProject> Items { get; } = [];

        public Task<OffPlanProject?> FindByIdAsync(Guid projectId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(p => p.Id == projectId));
        public Task<IReadOnlyList<OffPlanProject>> ListByAgencyAsync(Guid agencyId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OffPlanProject>>([.. Items.Where(p => p.AgencyId == agencyId)]);
        public Task<IReadOnlyList<OffPlanProject>> ListPublishedAsync(int offset, int take, string? governorate, Guid? agencyId = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OffPlanProject>>([.. Items.Where(p => p.IsPublished && (governorate == null || p.Governorate == governorate) && (agencyId == null || p.AgencyId == agencyId)).Skip(offset).Take(take)]);
        public Task<bool> TryAddAsync(OffPlanProject project, CancellationToken ct = default)
        {
            if (Items.Exists(item => item.Id == project.Id)) return Task.FromResult(false);
            Items.Add(project);
            return Task.FromResult(true);
        }
        public Task<bool> TrySaveAsync(OffPlanProject project, long expectedVersion, CancellationToken ct = default)
        {
            int idx = Items.FindIndex(p => p.Id == project.Id);
            if (idx >= 0)
            {
                Items[idx] = OffPlanProject.Restore(
                    project.Id, project.AgencyId, expectedVersion + 1,
                    project.Name, project.Description, project.Governorate, project.District,
                    project.ConstructionStatus, project.TotalUnits, project.MinPriceUsd, project.MaxPriceUsd,
                    project.ExpectedCompletion, project.IsPublished, project.CreatedAt,
                    project.SuspensionReason, project.ReviewRequestedAt, project.RejectionReason, project.WasPublished);
            }
            return Task.FromResult(true);
        }
        public Task<IReadOnlyList<string>> DeleteAsync(Guid projectId, CancellationToken ct = default)
        {
            Items.RemoveAll(p => p.Id == projectId);
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }
}
