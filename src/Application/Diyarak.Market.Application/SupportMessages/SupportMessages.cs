using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.SupportMessages;

public enum SupportTopic
{
    Inquiry = 1,
    Support = 2,
    Suggestion = 3,
    Complaint = 4,
    Advertising = 5,
}

/// <summary>What somebody wrote to Diyarak from the contact page (ADR-0206). It is deleted once a moderator closes it.</summary>
/// <param name="Id">The message.</param>
/// <param name="Topic">What it is about, as the sender chose.</param>
/// <param name="Name">The name that the sender gave.</param>
/// <param name="Contact">A phone number or an email address, as typed: where the answer goes.</param>
/// <param name="Text">The message itself.</param>
/// <param name="CreatedAt">When it arrived.</param>
public sealed record SupportMessage(Guid Id, SupportTopic Topic, string Name, string Contact, string Text, DateTimeOffset CreatedAt)
{
    public const int MaximumNameLength = 100;
    public const int MaximumContactLength = 100;
    public const int MaximumTextLength = 2000;
}

public sealed record SupportMessagePage(IReadOnlyList<SupportMessage> Items, bool HasMore);

public interface ISupportMessageStore
{
    public Task AddAsync(SupportMessage message, CancellationToken cancellationToken = default);

    /// <summary>Whether the same text from the same sender is open already.</summary>
    public Task<bool> ExistsAsync(string contact, string text, CancellationToken cancellationToken = default);

    public Task<int> CountSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>The longest waiting first.</summary>
    public Task<SupportMessagePage> ListAsync(int skip, int take, CancellationToken cancellationToken = default);

    /// <returns>Whether it was there.</returns>
    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public static class SupportMessageErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.message.invalid_request", "The name, contact, topic or text of the message is missing or too long.");

    public static Error TooManyMessages { get; } =
        Error.Conflict("market.message.too_many", "Too many messages arrived recently.");

    public static Error NotFound { get; } =
        Error.NotFound("moderation.message.not_found", "The message does not exist.");
}

public sealed class SendSupportMessageUseCase(ISupportMessageStore messages, TimeProvider timeProvider)
{
    /// <summary>For all senders together, so that nobody can bury the real messages from many addresses.</summary>
    public const int MaximumPerHour = 100;

    public async Task<Result> ExecuteAsync(SupportTopic topic, string? name, string? contact, string? text, CancellationToken cancellationToken = default)
    {
        name = name?.Trim();
        contact = contact?.Trim();
        text = text?.Trim();

        if (!Enum.IsDefined(topic) ||
            name is not { Length: > 0 and <= SupportMessage.MaximumNameLength } ||
            contact is not { Length: > 0 and <= SupportMessage.MaximumContactLength } ||
            text is not { Length: > 0 and <= SupportMessage.MaximumTextLength } ||
            name.Contains('\0') || contact.Contains('\0') || text.Contains('\0'))
        {
            return Result.Failure(SupportMessageErrors.InvalidRequest);
        }

        // Somebody whose answer got lost sends it again.
        if (await messages.ExistsAsync(contact, text, cancellationToken))
            return Result.Success();

        DateTimeOffset now = timeProvider.GetUtcNow();
        if (await messages.CountSinceAsync(now.AddHours(-1), cancellationToken) >= MaximumPerHour)
            return Result.Failure(SupportMessageErrors.TooManyMessages);

        await messages.AddAsync(new SupportMessage(Guid.NewGuid(), topic, name, contact, text, now), cancellationToken);
        return Result.Success();
    }
}

public sealed class ListSupportMessagesUseCase(ISupportMessageStore messages)
{
    public const int PageSize = 50;
    public const int MaximumPage = 200;

    public async Task<Result<SupportMessagePage>> ExecuteAsync(int page, CancellationToken cancellationToken = default) =>
        page is < 1 or > MaximumPage
            ? Result.Failure<SupportMessagePage>(SupportMessageErrors.InvalidRequest)
            : Result.Success(await messages.ListAsync((page - 1) * PageSize, PageSize, cancellationToken));
}

/// <summary>A moderator has answered a message, or it needs no answer. Nothing of it is kept.</summary>
public sealed class CloseSupportMessageUseCase(
    ISupportMessageStore messages,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public Task<Result> ExecuteAsync(Guid id, Guid moderatorUserId, CancellationToken cancellationToken = default) =>
        transactionRunner.ExecuteAsync(
            async token =>
            {
                if (!await messages.DeleteAsync(id, token))
                    return Result.Failure(SupportMessageErrors.NotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(timeProvider.GetUtcNow(), moderatorUserId, ModerationLogAction.SupportMessageClosed, ModerationLogSubject.SupportMessage, id),
                    token);
                return Result.Success();
            },
            cancellationToken);
}
