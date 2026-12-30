using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ModeratorUseCaseTests
{
    private const string AdministratorEmail = "u963911000111@example.test";
    private const string MemberEmail = "u963933000333@example.test";
    private static readonly Guid AdministratorId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid MemberId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private readonly Moderators _moderators = new();
    private readonly RecordingModerationLog _log = new();
    private readonly StubMarketTransactionRunner _transactions = new();
    private readonly FakeTimeProvider _time = new(Now);

    public ModeratorUseCaseTests()
    {
        _moderators.Accounts[MemberEmail] = MemberId;
        _moderators.Accounts[AdministratorEmail] = AdministratorId;
    }

    [Fact]
    public async Task Adding_binds_the_role_to_the_account_and_logs_it_in_one_transaction()
    {
        Result<Guid> result = await Add(" u963933000333@example.test ".Trim());

        Assert.True(result.IsSuccess);
        Assert.Equal(MemberId, result.Value);
        Moderator moderator = Assert.Single(_moderators.Stored);
        Assert.Equal(new Moderator(MemberId, Now, AdministratorId), moderator);
        Assert.Equal(1, _transactions.CallCount);

        ModerationLogEntry entry = Assert.Single(_log.Entries);
        Assert.Equal((ModerationLogAction.ModeratorAdded, ModerationLogSubject.Moderator, MemberId, AdministratorId), (entry.Action, entry.SubjectType, entry.SubjectId, entry.ModeratorUserId));
        Assert.Null(entry.Details);
        Assert.Null(entry.Note);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0933000333")]
    [InlineData("not a number")]
    public async Task Adding_refuses_numbers_not_in_international_format(string? email)
    {
        Assert.Equal(ModeratorErrors.InvalidRequest, (await Add(email)).Error);
        Assert.Empty(_moderators.Stored);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task Adding_refuses_configured_moderators_existing_moderators_and_unknown_numbers()
    {
        Assert.Equal(ModeratorErrors.AlreadyModerator, (await Add(AdministratorEmail)).Error);
        Assert.Equal(ModeratorErrors.AccountNotFound, (await Add("u963944000444@example.test")).Error);

        Assert.True((await Add(MemberEmail)).IsSuccess);
        Assert.Equal(ModeratorErrors.AlreadyModerator, (await Add(MemberEmail)).Error);

        Assert.Single(_moderators.Stored);
        Assert.Single(_log.Entries);
    }

    [Fact]
    public async Task Removing_ends_the_role_and_logs_it_and_a_second_removal_is_not_found()
    {
        await Add(MemberEmail);
        var remove = new RemoveModeratorUseCase(_moderators, _transactions, _log, _time);
        _time.Advance(TimeSpan.FromHours(1));

        Assert.True((await remove.ExecuteAsync(MemberId, AdministratorId)).IsSuccess);
        Assert.Empty(_moderators.Stored);
        ModerationLogEntry entry = _log.Entries[^1];
        Assert.Equal((ModerationLogAction.ModeratorRemoved, MemberId, Now.AddHours(1)), (entry.Action, entry.SubjectId, entry.OccurredAt));

        Assert.Equal(ModeratorErrors.NotFound, (await remove.ExecuteAsync(MemberId, AdministratorId)).Error);
        Assert.Equal(ModeratorErrors.InvalidRequest, (await remove.ExecuteAsync(Guid.Empty, AdministratorId)).Error);
        Assert.Equal(2, _log.Entries.Count);
    }

    [Fact]
    public async Task Listing_returns_configured_numbers_and_added_moderators()
    {
        await Add(MemberEmail);

        ModeratorList list = await new ListModeratorsUseCase(_moderators, _moderators).ExecuteAsync();

        Assert.Equal([AdministratorEmail], list.Configured);
        ModeratorItem item = Assert.Single(list.Added);
        Assert.Equal((MemberId, MemberEmail), (item.Moderator.UserId, item.Email));
    }

    private Task<Result<Guid>> Add(string? email) =>
        new AddModeratorUseCase(_moderators, _moderators, _moderators, _transactions, _log, _time)
            .ExecuteAsync(email, AdministratorId);

    private sealed class Moderators : IModeratorRepository, IAccountDirectory, IConfiguredModerators
    {
        public Dictionary<string, Guid> Accounts { get; } = [];

        public List<Moderator> Stored { get; } = [];

        public IReadOnlyList<string> Emails => [AdministratorEmail];

        public bool Contains(EmailAddress email) => email.Value == AdministratorEmail;

        public Task<Guid?> FindUserIdAsync(EmailAddress email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Accounts.TryGetValue(email.Value, out Guid id) ? id : (Guid?)null);

        public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.Exists(moderator => moderator.UserId == userId));

        public Task<IReadOnlyList<ModeratorItem>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModeratorItem>>(
                [.. Stored.Select(moderator => new ModeratorItem(moderator, Accounts.FirstOrDefault(pair => pair.Value == moderator.UserId).Key))]);

        public Task<bool> TryAddAsync(Moderator moderator, CancellationToken cancellationToken = default)
        {
            Stored.Add(moderator);
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.RemoveAll(moderator => moderator.UserId == userId) > 0);
    }
}
