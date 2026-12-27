using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Company;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ProfileChangeTests
{
    private static readonly DateTimeOffset First = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Second = First.AddHours(3);

    [Fact]
    public void Changes_of_a_published_contractor_add_up_and_keep_the_first_name_and_time()
    {
        Contractor contractor = PublishedContractor();

        Change(contractor, "ورشة جديدة", "وصف", "Aleppo", ContractorSpecialty.Painting, First);
        Assert.Equal(new ProfileChanges(ProfileChange.Name, "ورشة", First, First), contractor.Changes);

        Change(contractor, "اسم ثالث", "وصف آخر", "Homs", ContractorSpecialty.Electrical, Second);
        Assert.Equal(
            new ProfileChanges(ProfileChange.Name | ProfileChange.Description | ProfileChange.Place | ProfileChange.Specialty, "ورشة", First, Second),
            contractor.Changes);

        // Saving the same again is no change.
        Change(contractor, "اسم ثالث", "وصف آخر", "Homs", ContractorSpecialty.Electrical, Second.AddHours(1));
        Assert.Equal(Second, contractor.Changes!.LastAt);
    }

    [Fact]
    public void A_name_that_changes_after_something_else_is_still_told()
    {
        Contractor contractor = PublishedContractor();

        Change(contractor, "ورشة", "وصف آخر", "Aleppo", ContractorSpecialty.Painting, First);
        Assert.Null(contractor.Changes!.PreviousName);
        Change(contractor, "اسم آخر", "وصف آخر", "Aleppo", ContractorSpecialty.Painting, Second);

        Assert.Equal(("ورشة", First), (contractor.Changes!.PreviousName, contractor.Changes.FirstAt));
    }

    [Fact]
    public void What_moderators_see_anyway_is_not_noted_and_taking_down_answers_the_changes()
    {
        Contractor draft = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "ورشة", "وصف", "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", First);
        Change(draft, "اسم آخر", null, "Homs", ContractorSpecialty.Tiling, First);
        Assert.Null(draft.Changes);

        Contractor contractor = PublishedContractor();
        Change(contractor, "اسم آخر", null, "Homs", ContractorSpecialty.Tiling, notedAt: null);
        Assert.Null(contractor.Changes);

        // Taking it back does not hide the change.
        contractor.Unpublish();
        Change(contractor, "اسم ثالث", null, "Homs", ContractorSpecialty.Tiling, First);
        contractor.Publish();
        Assert.Equal("اسم آخر", contractor.Changes!.PreviousName);

        contractor.Suspend("السبب");
        Assert.Null(contractor.Changes);
        Change(contractor, "ورشة", null, "Homs", ContractorSpecialty.Tiling, Second);
        contractor.Reinstate();
        Assert.Null(contractor.Changes);
    }

    [Fact]
    public void Prices_units_and_progress_of_a_project_are_not_noted()
    {
        OffPlanProject project = OffPlanProject.Create(Guid.NewGuid(), Guid.NewGuid(), "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, First);
        project.Publish();

        project.Update("أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.UnderConstruction, 20, 100, 200, new DateOnly(2028, 1, 1), First);
        Assert.Null(project.Changes);
        project.Update("أبراج", "وصف", "Aleppo", "العزيزية", ConstructionStatus.UnderConstruction, 20, 100, 200, null, First);
        Assert.Equal(new ProfileChanges(ProfileChange.Description | ProfileChange.Place, null, First, First), project.Changes);

        project.Suspend("السبب");
        Assert.Null(project.Changes);
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.Off, false)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, true)]
    [InlineData(ReviewBeforePublicationMode.All, true)]
    public void Changes_are_noted_with_the_same_setting_as_for_listings(ReviewBeforePublicationMode mode, bool noted)
    {
        Assert.Equal(noted, new ContractorReviewPolicy(mode).NotesChanges);
        Assert.Equal(noted, new ProjectReviewPolicy(mode).NotesChanges);
    }

    [Theory]
    [InlineData(ModerationLogSubject.Project, ModerationLogAction.ProjectChangesAccepted)]
    [InlineData(ModerationLogSubject.Contractor, ModerationLogAction.ContractorChangesAccepted)]
    public async Task Accepting_is_logged_once_and_refused_when_the_owner_changed_more(ModerationLogSubject subject, ModerationLogAction action)
    {
        var store = new Store { LastAt = Second };
        var log = new RecordingModerationLog();
        var accept = new AcceptProfileChangesUseCase(store, new StubMarketTransactionRunner(), log, TimeProvider.System);
        (Guid id, Guid moderator) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(
            subject == ModerationLogSubject.Project ? OffPlanProjectErrors.ConcurrentModification : ContractorErrors.ConcurrentModification,
            (await accept.ExecuteAsync(subject, id, moderator, First)).Error);
        Assert.Empty(log.Entries);

        Assert.True((await accept.ExecuteAsync(subject, id, moderator, Second)).IsSuccess);
        // Another moderator with the same page.
        Assert.True((await accept.ExecuteAsync(subject, id, moderator, Second)).IsSuccess);
        ModerationLogEntry entry = Assert.Single(log.Entries);
        Assert.Equal((action, subject, id), (entry.Action, entry.SubjectType, entry.SubjectId));

        Assert.Equal(ModerationErrors.InvalidRequest, (await accept.ExecuteAsync(ModerationLogSubject.Listing, id, moderator, Second)).Error);
    }

    private static Contractor PublishedContractor()
    {
        Contractor contractor = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "ورشة", "وصف", "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", First);
        contractor.Publish();
        return contractor;
    }

    private static void Change(Contractor contractor, string name, string? description, string governorate, ContractorSpecialty specialty, DateTimeOffset? notedAt) =>
        contractor.Update(name, description, governorate, null, specialty, "+963944111222", notedAt);

    private sealed class Store : IProfileChangeStore
    {
        public DateTimeOffset? LastAt { get; set; }

        public Task<bool> ForgetAsync(ModerationLogSubject subject, Guid id, DateTimeOffset lastAt, CancellationToken cancellationToken = default)
        {
            bool forgotten = LastAt <= lastAt;
            if (forgotten)
                LastAt = null;
            return Task.FromResult(forgotten);
        }

        public Task NoteProjectPhotosAsync(Guid projectId, DateTimeOffset at, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NoteContractorPhotosAsync(Guid contractorId, DateTimeOffset at, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> HasAnyAsync(ModerationLogSubject subject, Guid id, CancellationToken cancellationToken = default) => Task.FromResult(LastAt is not null);
    }
}
