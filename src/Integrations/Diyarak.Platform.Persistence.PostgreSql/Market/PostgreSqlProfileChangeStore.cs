using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlProfileChangeStore(PlatformDbContext context) : IProfileChangeStore
{
    public async Task<bool> ForgetAsync(ModerationLogSubject subject, Guid id, DateTimeOffset lastAt, CancellationToken cancellationToken = default) =>
        (subject == ModerationLogSubject.Project
            ? await context.MarketOffPlanProjects
                .Where(project => project.Id == id && project.ChangedLastAt <= lastAt)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(project => project.ChangedWhat, (int?)null)
                        .SetProperty(project => project.PreviousName, (string?)null)
                        .SetProperty(project => project.ChangedFirstAt, (DateTimeOffset?)null)
                        .SetProperty(project => project.ChangedLastAt, (DateTimeOffset?)null),
                    cancellationToken)
            : await context.MarketContractors
                .Where(contractor => contractor.Id == id && contractor.ChangedLastAt <= lastAt)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(contractor => contractor.ChangedWhat, (int?)null)
                        .SetProperty(contractor => contractor.PreviousName, (string?)null)
                        .SetProperty(contractor => contractor.ChangedFirstAt, (DateTimeOffset?)null)
                        .SetProperty(contractor => contractor.ChangedLastAt, (DateTimeOffset?)null),
                    cancellationToken)) > 0;

    public Task NoteProjectPhotosAsync(Guid projectId, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.MarketOffPlanProjects
            .Where(project => project.Id == projectId && project.WasPublished && project.SuspensionReason == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(project => project.ChangedWhat, project => (project.ChangedWhat ?? 0) | (int)ProfileChange.Photos)
                    .SetProperty(project => project.ChangedFirstAt, project => project.ChangedFirstAt ?? at)
                    .SetProperty(project => project.ChangedLastAt, at)
                    .SetProperty(project => project.Version, project => project.Version + 1),
                cancellationToken);

    public Task NoteContractorPhotosAsync(Guid contractorId, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.MarketContractors
            .Where(contractor => contractor.Id == contractorId && contractor.WasPublished && contractor.SuspensionReason == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(contractor => contractor.ChangedWhat, contractor => (contractor.ChangedWhat ?? 0) | (int)ProfileChange.Photos)
                    .SetProperty(contractor => contractor.ChangedFirstAt, contractor => contractor.ChangedFirstAt ?? at)
                    .SetProperty(contractor => contractor.ChangedLastAt, at)
                    .SetProperty(contractor => contractor.Version, contractor => contractor.Version + 1),
                cancellationToken);

    public Task<bool> HasAnyAsync(ModerationLogSubject subject, Guid id, CancellationToken cancellationToken = default) =>
        subject == ModerationLogSubject.Project
            ? context.MarketOffPlanProjects.AnyAsync(project => project.Id == id && project.ChangedWhat != null, cancellationToken)
            : context.MarketContractors.AnyAsync(contractor => contractor.Id == id && contractor.ChangedWhat != null, cancellationToken);
}
