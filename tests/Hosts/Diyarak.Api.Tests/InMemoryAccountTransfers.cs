using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Diyarak.Api.Tests;

/// <summary>Stand-in for the table of accounts that wait for another number, and for the message to the old one (ADR-0270).</summary>
internal sealed class InMemoryAccountTransfers : IEmailTransferRepository, IAccountTransferRepository, IAccountTransferNotifier
{
    public Dictionary<Guid, EmailTransfer> Stored { get; } = [];

    public List<string> Told { get; } = [];

    public Task<EmailTransfer?> FindForEmailAsync(EmailAddress newEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stored.Values.SingleOrDefault(transfer => transfer.NewEmail == newEmail));

    public Task CompleteAsync(EmailTransfer transfer, CancellationToken cancellationToken = default) => StopAsync(transfer.UserId, cancellationToken);

    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default) => RemoveAsync(userId, cancellationToken);

    public Task<IReadOnlyList<AccountTransferItem>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AccountTransferItem>>([.. Stored.Values.Select(transfer =>
            new AccountTransferItem(transfer.UserId, null, transfer.NewEmail.Value, transfer.RequestedAt, transfer.ReadyAt, transfer.ExpiresAt))]);

    public Task<bool> TryAddAsync(Guid userId, EmailAddress newEmail, DateTimeOffset requestedAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stored.TryAdd(userId, new EmailTransfer(userId, newEmail, requestedAt)));

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Stored.Remove(userId));

    public Task NotifyStartedAsync(EmailAddress oldEmail)
    {
        Told.Add(oldEmail.Value);
        return Task.CompletedTask;
    }
}

internal static class InMemoryAccountTransfersRegistration
{
    internal static InMemoryAccountTransfers AddAccountTransfers(this IServiceCollection services)
    {
        var transfers = new InMemoryAccountTransfers();
        services.RemoveAll<IEmailTransferRepository>();
        services.AddSingleton<IEmailTransferRepository>(transfers);
        services.RemoveAll<IAccountTransferRepository>();
        services.AddSingleton<IAccountTransferRepository>(transfers);
        services.RemoveAll<IAccountTransferNotifier>();
        services.AddSingleton<IAccountTransferNotifier>(transfers);
        return transfers;
    }
}
