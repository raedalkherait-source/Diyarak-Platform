using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.Tests;

/// <summary>Stand-in for the table of accounts that wait for another number, and for the message to the old one (ADR-0270).</summary>
internal sealed class InMemoryAccountTransfers : IPhoneTransferRepository, IAccountTransferRepository, IAccountTransferNotifier
{
    public Dictionary<Guid, PhoneTransfer> Stored { get; } = [];

    public List<string> Told { get; } = [];

    public Task<PhoneTransfer?> FindForNumberAsync(PhoneNumber newNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stored.Values.SingleOrDefault(transfer => transfer.NewNumber == newNumber));

    public Task CompleteAsync(PhoneTransfer transfer, CancellationToken cancellationToken = default) => StopAsync(transfer.UserId, cancellationToken);

    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default) => RemoveAsync(userId, cancellationToken);

    public Task<IReadOnlyList<AccountTransferItem>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AccountTransferItem>>([.. Stored.Values.Select(transfer =>
            new AccountTransferItem(transfer.UserId, null, transfer.NewNumber.Value, transfer.RequestedAt, transfer.ReadyAt, transfer.ExpiresAt))]);

    public Task<bool> TryAddAsync(Guid userId, PhoneNumber newPhoneNumber, DateTimeOffset requestedAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stored.TryAdd(userId, new PhoneTransfer(userId, newPhoneNumber, requestedAt)));

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Stored.Remove(userId));

    public Task NotifyStartedAsync(PhoneNumber oldNumber)
    {
        Told.Add(oldNumber.Value);
        return Task.CompletedTask;
    }
}

internal static class InMemoryAccountTransfersRegistration
{
    internal static InMemoryAccountTransfers AddAccountTransfers(this IServiceCollection services)
    {
        var transfers = new InMemoryAccountTransfers();
        services.RemoveAll<IPhoneTransferRepository>();
        services.AddSingleton<IPhoneTransferRepository>(transfers);
        services.RemoveAll<IAccountTransferRepository>();
        services.AddSingleton<IAccountTransferRepository>(transfers);
        services.RemoveAll<IAccountTransferNotifier>();
        services.AddSingleton<IAccountTransferNotifier>(transfers);
        return transfers;
    }
}
