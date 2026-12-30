using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

/// <summary>Starting and stopping the transfer of an account to another number (ADR-0270).</summary>
public sealed class AccountTransferTests
{
    private const string Old = "u963911270001@example.test";
    private const string New = "u963911270002@example.test";
    private const string Administrator = "u963911270003@example.test";
    private const string Reason = "Called back and knew the listings";

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid AdministratorId = Guid.NewGuid();

    private readonly Store _store = new();
    private readonly RecordingModerationLog _log = new();
    private readonly StubMarketTransactionRunner _transactions = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Starting_tells_the_old_number_and_the_log()
    {
        Assert.True((await StartAsync(Old, New, $" {Reason} ")).IsSuccess);

        Assert.Equal((UserId, New), Assert.Single(_store.Waiting));
        Assert.Equal([Old], _store.Told);
        ModerationLogEntry entry = Assert.Single(_log.Entries);
        Assert.Equal((ModerationLogAction.AccountTransferStarted, ModerationLogSubject.Account, UserId, Reason), (entry.Action, entry.SubjectType, entry.SubjectId, entry.Note));

        Assert.Equal(AccountTransferErrors.AlreadyStarted, (await StartAsync(Old, New, Reason)).Error);
        Assert.Single(_store.Told);

        var stop = new StopAccountTransferUseCase(_store, _transactions, _log, _time);
        Assert.True((await stop.ExecuteAsync(UserId, AdministratorId)).IsSuccess);
        Assert.Equal(AccountTransferErrors.NotFound, (await stop.ExecuteAsync(UserId, AdministratorId)).Error);
        Assert.Equal(ModerationLogAction.AccountTransferStopped, _log.Entries[^1].Action);
    }

    [Fact]
    public async Task What_is_missing_or_not_possible_is_refused()
    {
        Assert.Equal(AccountTransferErrors.InvalidRequest, (await StartAsync("0911270001", New, Reason)).Error);
        Assert.Equal(AccountTransferErrors.InvalidRequest, (await StartAsync(Old, null, Reason)).Error);
        Assert.Equal(AccountTransferErrors.InvalidRequest, (await StartAsync(Old, Old, Reason)).Error);
        Assert.Equal(AccountTransferErrors.ReasonRequired, (await StartAsync(Old, New, "   ok      ")).Error);
        Assert.Equal(AccountTransferErrors.ReasonRequired, (await StartAsync(Old, New, new string('a', 501))).Error);
        Assert.Equal(AccountTransferErrors.Administrator, (await StartAsync(Administrator, New, Reason)).Error);
        Assert.Equal(AccountTransferErrors.Administrator, (await StartAsync(Old, Administrator, Reason)).Error);
        Assert.Equal(AccountTransferErrors.AccountNotFound, (await StartAsync(New, "u963911270004@example.test", Reason)).Error);
        _store.Accounts[New] = Guid.NewGuid();
        Assert.Equal(AccountTransferErrors.EmailTaken, (await StartAsync(Old, New, Reason)).Error);
        Assert.Empty(_store.Waiting);
        Assert.Empty(_store.Told);
        Assert.Empty(_log.Entries);
    }

    private Task<Result> StartAsync(string? oldEmail, string? newEmail, string? reason) =>
        new StartAccountTransferUseCase(_store, _store, _store, _store, _transactions, _log, _time)
            .ExecuteAsync(oldEmail, newEmail, reason, AdministratorId);

    private sealed class Store : IAccountTransferRepository, IAccountDirectory, IConfiguredModerators, IAccountTransferNotifier
    {
        public Dictionary<string, Guid> Accounts { get; } = new() { [Old] = UserId };

        public List<(Guid UserId, string Email)> Waiting { get; } = [];

        public List<string> Told { get; } = [];

        public IReadOnlyList<string> Emails => [Administrator];

        public bool Contains(EmailAddress email) => email.Value == Administrator;

        public Task<Guid?> FindUserIdAsync(EmailAddress email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Accounts.TryGetValue(email.Value, out Guid id) ? id : (Guid?)null);

        public Task<IReadOnlyList<AccountTransferItem>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AccountTransferItem>>([]);

        public Task<bool> TryAddAsync(Guid userId, EmailAddress newEmail, DateTimeOffset requestedAt, CancellationToken cancellationToken = default)
        {
            if (Waiting.Exists(transfer => transfer.UserId == userId))
                return Task.FromResult(false);

            Waiting.Add((userId, newEmail.Value));
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Waiting.RemoveAll(transfer => transfer.UserId == userId) > 0);

        public Task NotifyStartedAsync(EmailAddress oldEmail)
        {
            Told.Add(oldEmail.Value);
            return Task.CompletedTask;
        }
    }
}
