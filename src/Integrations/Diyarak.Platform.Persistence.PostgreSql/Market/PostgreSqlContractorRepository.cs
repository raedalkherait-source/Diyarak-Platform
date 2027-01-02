using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlContractorRepository(PlatformDbContext context)
    : IContractorRepository
{
    public async Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var record = await context.MarketContractors
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        var record = await context.MarketContractors
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.OwnerUserId == ownerUserId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public Task<bool> TryAddAsync(Contractor contractor, CancellationToken cancellationToken = default) =>
        context.TryInsertAsync(FromDomain(contractor), cancellationToken);

    public async Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default)
    {
        var record = FromDomain(contractor);
        record.Version = expectedVersion + 1;

        context.MarketContractors.Attach(record);
        context.Entry(record).State = EntityState.Modified;
        context.Entry(record).Property(r => r.Version).OriginalValue = expectedVersion;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            contractor.SavedAs(record.Version);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        finally
        {
            context.Entry(record).State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken = default)
    {
        // One SaveChanges, so the profile, its photos, reviews and reports go together or not at all. The version is
        // the concurrency token, so a profile changed since it was read is left alone.
        var record = await context.MarketContractors
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (record is null || record.Version != expectedVersion)
            return null;

        context.MarketContractors.Remove(record);
        context.MarketListingDailyStatistics.RemoveRange(
            await context.MarketListingDailyStatistics
                .Where(statistics => statistics.ListingId == id)
                .ToListAsync(cancellationToken));
        context.MarketContractorReports.RemoveRange(
            await context.MarketContractorReports
                .Where(report => report.ContractorId == id)
                .ToListAsync(cancellationToken));
        List<MarketContractorPhotoRecord> photos = await context.MarketContractorPhotos
            .Where(photo => photo.ListingId == id)
            .ToListAsync(cancellationToken);
        List<string> photoFiles = [.. photos.Select(photo => photo.StorageKey)];
        context.MarketContractorPhotos.RemoveRange(photos);
        context.QueuePhotoFileDeletions(photoFiles);
        await context.RemoveReviewsAsync(
            context.MarketReviews
                .Where(review => review.SubjectType == (int)ReviewSubjectType.Contractor && review.SubjectId == id),
            cancellationToken);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return photoFiles;
        }
        catch (DbUpdateException exception) when (exception.LostRace())
        {
            context.ChangeTracker.Clear();
            return null;
        }
    }

    private static MarketContractorRecord FromDomain(Contractor c) => new()
    {
        Id = c.Id,
        OwnerUserId = c.OwnerUserId,
        Version = c.Version,
        Name = c.Name,
        Description = c.Description,
        Governorate = c.Governorate,
        District = c.District,
        Specialty = (int)c.Specialty,
        Phone = c.Phone,
        IsPublished = c.IsPublished,
        SuspensionReason = c.SuspensionReason,
        RejectionReason = c.RejectionReason,
        WasPublished = c.WasPublished,
        ReviewRequestedAt = c.ReviewRequestedAt,
        ChangedWhat = (int?)c.Changes?.What,
        PreviousName = c.Changes?.PreviousName,
        ChangedFirstAt = c.Changes?.FirstAt,
        ChangedLastAt = c.Changes?.LastAt,
        CreatedAt = c.CreatedAt,
    };

    internal static Contractor ToDomain(MarketContractorRecord r) =>
        Contractor.Restore(
            r.Id, r.OwnerUserId, r.Version,
            r.Name, r.Description,
            r.Governorate, r.District,
            (ContractorSpecialty)r.Specialty,
            r.Phone, r.IsPublished, r.CreatedAt,
            r.SuspensionReason, r.ReviewRequestedAt,
            r.RejectionReason, r.WasPublished,
            r.ChangedWhat is { } what ? new ProfileChanges((ProfileChange)what, r.PreviousName, r.ChangedFirstAt!.Value, r.ChangedLastAt!.Value) : null);
}
