using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Tests;

/// <summary>A database backup that is late, no photo backup, two stuck files, and codes that fail.</summary>
internal sealed class StubSystemStatusStore : ISystemStatusStore
{
    public static readonly DateTimeOffset BackupAt = new(2020, 1, 1, 3, 0, 0, TimeSpan.Zero);

    public Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new BackupStates(new BackupState(BackupAt, BackupAt.AddHours(26)), null, Update: new BackupState(BackupAt, BackupAt.AddDays(40))));

    public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default) => Task.FromResult(2);

    public Task<int> CountUnusedNewAddressCodesAsync(DateTimeOffset since, CancellationToken cancellationToken = default) => Task.FromResult(100);

    public Task<SignInCodeState> GetSignInCodesAsync(DateTimeOffset since, DateTimeOffset sentBefore, DateTimeOffset usableBefore, CancellationToken cancellationToken = default) =>
        Task.FromResult(new SignInCodeState(3, 7, 100));
}
