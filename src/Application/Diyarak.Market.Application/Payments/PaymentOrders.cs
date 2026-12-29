using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Payments;

/// <summary>What can be bought (ADR-0071).</summary>
public enum PaymentProduct
{
    FeaturedListing7Days = 1,
    FeaturedListing30Days = 2,
}

/// <summary>Local payment channels; each is confirmed manually by an administrator.</summary>
public enum PaymentMethod
{
    BankTransfer = 1,
    SyriatelCash = 2,
    MtnCash = 3,
}

public enum PaymentOrderStatus
{
    Pending = 1,
    Paid = 2,
    Rejected = 3,
}

public sealed record PaymentPrice(decimal Amount, string Currency);

/// <summary>Prices and payment instructions, configured by the operator.</summary>
public interface IPaymentCatalog
{
    public PaymentPrice? FindPrice(PaymentProduct product);

    /// <summary>Instructions shown to the payer (account, wallet number…); <c>null</c> when the method is not offered.</summary>
    public string? FindInstructions(PaymentMethod method);
}

public static class PaymentProducts
{
    public static int FeaturedDays(PaymentProduct product) => product switch
    {
        PaymentProduct.FeaturedListing7Days => 7,
        PaymentProduct.FeaturedListing30Days => 30,
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };
}

/// <summary>An order paid outside the platform and confirmed by an administrator.</summary>
public sealed class PaymentOrder
{
    public const int MinimumReferenceLength = 3;
    public const int MaximumReferenceLength = 60;
    public const int MaximumNoteLength = 300;

    private PaymentOrder(
        Guid id,
        Guid userId,
        PaymentProduct product,
        Guid listingId,
        PaymentPrice price,
        PaymentMethod method,
        string payerReference,
        DateTimeOffset createdAt)
    {
        Id = id;
        UserId = userId;
        Product = product;
        ListingId = listingId;
        Price = price;
        Method = method;
        PayerReference = payerReference;
        CreatedAt = createdAt;
        Status = PaymentOrderStatus.Pending;
    }

    public Guid Id { get; }
    public Guid UserId { get; }
    public PaymentProduct Product { get; }
    public Guid ListingId { get; }
    public PaymentPrice Price { get; }
    public PaymentMethod Method { get; }

    /// <summary>Transfer or wallet transaction number entered by the payer.</summary>
    public string PayerReference { get; }

    public DateTimeOffset CreatedAt { get; }
    public PaymentOrderStatus Status { get; private set; }
    public string? DecisionNote { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Guid? DecidedBy { get; private set; }

    public static PaymentOrder Create(Guid id, Guid userId, PaymentProduct product, Guid listingId, PaymentPrice price, PaymentMethod method, string payerReference, DateTimeOffset createdAt)
    {
        string reference = (payerReference ?? string.Empty).Trim();
        if (reference.Length is < MinimumReferenceLength or > MaximumReferenceLength || reference.Any(char.IsControl))
            throw new ArgumentException("The payment reference is invalid.", nameof(payerReference));

        if (!Enum.IsDefined(product) || !Enum.IsDefined(method))
            throw new ArgumentException("Unknown product or payment method.");

        return new PaymentOrder(id, userId, product, listingId, price, method, reference, createdAt);
    }

    public static PaymentOrder Restore(
        Guid id, Guid userId, PaymentProduct product, Guid listingId, PaymentPrice price, PaymentMethod method, string payerReference,
        DateTimeOffset createdAt, PaymentOrderStatus status, string? decisionNote, DateTimeOffset? decidedAt, Guid? decidedBy) =>
        new(id, userId, product, listingId, price, method, payerReference, createdAt)
        {
            Status = status,
            DecisionNote = decisionNote,
            DecidedAt = decidedAt,
            DecidedBy = decidedBy,
        };

    public void Confirm(Guid moderatorId, DateTimeOffset at)
    {
        EnsurePending();
        Status = PaymentOrderStatus.Paid;
        DecidedAt = at;
        DecidedBy = moderatorId;
    }

    public void Reject(Guid moderatorId, string note, DateTimeOffset at)
    {
        EnsurePending();
        string trimmed = (note ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > MaximumNoteLength)
            throw new ArgumentException("A rejection needs a short note.", nameof(note));

        Status = PaymentOrderStatus.Rejected;
        DecisionNote = trimmed;
        DecidedAt = at;
        DecidedBy = moderatorId;
    }

    private void EnsurePending()
    {
        if (Status != PaymentOrderStatus.Pending)
            throw new InvalidOperationException("Only a pending order can be decided.");
    }
}

/// <summary>An order awaiting confirmation, with its listing's status; <c>null</c> when the listing is gone.</summary>
public sealed record PendingPaymentOrder(PaymentOrder Order, ListingStatus? ListingStatus);

public interface IPaymentOrderStore
{
    /// <summary>Returns <see langword="false"/> when a payment for the listing is already waiting (ADR-0161).</summary>
    public Task<bool> TryAddAsync(PaymentOrder order, CancellationToken cancellationToken = default);

    public Task<PaymentOrder?> FindAsync(Guid orderId, CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<PaymentOrder>> ListByUserAsync(Guid userId, int take, CancellationToken cancellationToken = default);

    /// <summary>Orders awaiting confirmation, oldest first.</summary>
    public Task<IReadOnlyList<PendingPaymentOrder>> ListPendingAsync(int take, CancellationToken cancellationToken = default);

    public Task<bool> HasPendingForListingAsync(Guid listingId, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the order was decided meanwhile.</returns>
    public Task<bool> TrySaveDecisionAsync(PaymentOrder order, CancellationToken cancellationToken = default);
}

/// <summary>Featured periods per Listing.</summary>
public interface IListingPromotionStore
{
    /// <summary>The end of the Listing's latest promotion that is still running at <paramref name="now"/>.</summary>
    public Task<DateTimeOffset?> FindActiveUntilAsync(Guid listingId, DateTimeOffset now, CancellationToken cancellationToken = default);

    public Task AddAsync(Guid listingId, Guid orderId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken = default);

    /// <summary>How much of the Listing's featured periods lies between the two times (ADR-0274).</summary>
    public Task<TimeSpan> FindPassedAsync(Guid listingId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);

    /// <summary>Lets the latest period end later by <paramref name="time"/>, counted from now when it has ended.</summary>
    public Task GiveBackAsync(Guid listingId, TimeSpan time, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>
    /// The publisher's published Listings whose last featured period ends between the two times, latest first. Without those
    /// that have a payment waiting (ADR-0275).
    /// </summary>
    public Task<IReadOnlyList<FeaturedPeriodEnd>> ListEndsAsync(Guid publisherUserId, DateTimeOffset from, DateTimeOffset to, int take, CancellationToken cancellationToken = default);
}

/// <summary>When a Listing stops being featured, or did.</summary>
public sealed record FeaturedPeriodEnd(Guid ListingId, string? Headline, DateTimeOffset EndsAt);

/// <summary>Featured periods that end within three days or ended in the last week (ADR-0275).</summary>
public sealed class ListFeaturedPeriodEndsUseCase(IListingPromotionStore promotions, TimeProvider timeProvider)
{
    public const int Maximum = 10;

    public Task<IReadOnlyList<FeaturedPeriodEnd>> ExecuteAsync(Guid publisherUserId, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        return promotions.ListEndsAsync(publisherUserId, now.AddDays(-7), now.AddDays(3), Maximum, cancellationToken);
    }
}

public static class PaymentErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.payment.invalid_request", "The product, payment method and reference must be valid.");

    public static Error NotOffered { get; } =
        Error.Validation("market.payment.not_offered", "This product or payment method is not offered.");

    public static Error ListingNotFound { get; } =
        Error.NotFound("market.payment.listing_not_found", "The Listing does not exist.");

    public static Error ListingNotPublished { get; } =
        Error.Conflict("market.payment.listing_not_published", "Only a published Listing can be featured.");

    public static Error PendingExists { get; } =
        Error.Conflict("market.payment.pending_exists", "This Listing already has a payment awaiting confirmation.");

    public static Error ListingNotShown { get; } =
        Error.Conflict("market.payment.listing_not_shown", "The Listing is not published, so its featured period cannot start yet.");

    public static Error NotFound { get; } =
        Error.NotFound("market.payment.not_found", "The order does not exist.");

    public static Error AlreadyDecided { get; } =
        Error.Conflict("market.payment.already_decided", "The order was already confirmed or rejected.");
}

/// <summary>The owner orders a featured period for one of their published Listings.</summary>
public sealed class CreatePaymentOrderUseCase(
    IMarketListingRepository listings,
    IPaymentOrderStore orders,
    IPaymentCatalog catalog,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public async Task<Result<PaymentOrder>> ExecuteAsync(
        Guid actorUserId,
        Guid listingId,
        PaymentProduct product,
        PaymentMethod method,
        string payerReference,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty || listingId == Guid.Empty || !Enum.IsDefined(product) || !Enum.IsDefined(method))
            return Result.Failure<PaymentOrder>(PaymentErrors.InvalidRequest);

        if (catalog.FindPrice(product) is not { } price || catalog.FindInstructions(method) is null)
            return Result.Failure<PaymentOrder>(PaymentErrors.NotOffered);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                MarketListing? listing = await listings.FindByIdAsync(listingId, token);
                if (listing is null || listing.PublisherUserId != actorUserId)
                    return Result.Failure<PaymentOrder>(PaymentErrors.ListingNotFound);

                if (listing.Status != ListingStatus.Published)
                    return Result.Failure<PaymentOrder>(PaymentErrors.ListingNotPublished);

                if (await orders.HasPendingForListingAsync(listingId, token))
                    return Result.Failure<PaymentOrder>(PaymentErrors.PendingExists);

                PaymentOrder order;
                try
                {
                    order = PaymentOrder.Create(Guid.NewGuid(), actorUserId, product, listingId, price, method, payerReference, timeProvider.GetUtcNow());
                }
                catch (ArgumentException)
                {
                    return Result.Failure<PaymentOrder>(PaymentErrors.InvalidRequest);
                }

                return await orders.TryAddAsync(order, token)
                    ? Result.Success(order)
                    : Result.Failure<PaymentOrder>(PaymentErrors.PendingExists);
            },
            cancellationToken);
    }
}

public enum PaymentDecision
{
    Confirm = 1,
    Reject = 2,
}

/// <summary>
/// An administrator confirms a payment they verified in the bank or wallet account, which starts
/// (or extends) the featured period; or rejects it with a note. A payment is confirmed only while its
/// listing is published, because the paid days would pass unseen otherwise; until then the order waits
/// (ADR-0115). The payer gets a notice of either decision.
/// </summary>
public sealed class DecidePaymentOrderUseCase(
    IPaymentOrderStore orders,
    IMarketListingRepository listings,
    IListingPromotionStore promotions,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    public async Task<Result<PaymentOrder>> ExecuteAsync(
        Guid orderId,
        Guid moderatorId,
        PaymentDecision decision,
        string? note,
        CancellationToken cancellationToken = default)
    {
        if (orderId == Guid.Empty || moderatorId == Guid.Empty || !Enum.IsDefined(decision))
            return Result.Failure<PaymentOrder>(PaymentErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                PaymentOrder? order = await orders.FindAsync(orderId, token);
                if (order is null)
                    return Result.Failure<PaymentOrder>(PaymentErrors.NotFound);

                DateTimeOffset now = timeProvider.GetUtcNow();
                try
                {
                    if (decision == PaymentDecision.Confirm)
                        order.Confirm(moderatorId, now);
                    else
                        order.Reject(moderatorId, note ?? string.Empty, now);
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure<PaymentOrder>(PaymentErrors.AlreadyDecided);
                }
                catch (ArgumentException)
                {
                    return Result.Failure<PaymentOrder>(PaymentErrors.InvalidRequest);
                }

                if (decision == PaymentDecision.Confirm &&
                    await listings.FindByIdAsync(order.ListingId, token) is not { Status: ListingStatus.Published })
                {
                    return Result.Failure<PaymentOrder>(PaymentErrors.ListingNotShown);
                }

                if (!await orders.TrySaveDecisionAsync(order, token))
                    return Result.Failure<PaymentOrder>(PaymentErrors.AlreadyDecided);

                if (decision == PaymentDecision.Confirm)
                {
                    // A new period starts when the current one ends, so paying early never loses days.
                    DateTimeOffset start = await promotions.FindActiveUntilAsync(order.ListingId, now, token) is { } until && until > now ? until : now;
                    await promotions.AddAsync(order.ListingId, order.Id, start, start.AddDays(PaymentProducts.FeaturedDays(order.Product)), token);
                }

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now,
                        moderatorId,
                        decision == PaymentDecision.Confirm ? ModerationLogAction.PaymentConfirmed : ModerationLogAction.PaymentRejected,
                        ModerationLogSubject.PaymentOrder,
                        order.Id,
                        decision == PaymentDecision.Reject ? note : null,
                        string.Create(CultureInfo.InvariantCulture, $"listingId={order.ListingId}; product={order.Product}; amount={order.Price.Amount} {order.Price.Currency}")),
                    token);

                // The payer may have deleted their account; the order stays for the accounts.
                if (order.UserId != Guid.Empty)
                {
                    await notices.RecordAsync(
                        order.Id,
                        decision == PaymentDecision.Confirm ? OwnerNoticeKind.PaymentConfirmed : OwnerNoticeKind.PaymentRejected,
                        now,
                        token);
                }

                return Result.Success(order);
            },
            cancellationToken);
    }
}
