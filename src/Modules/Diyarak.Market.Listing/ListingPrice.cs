using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Listing;

public sealed class ListingPrice : ValueObject
{
    private ListingPrice(Money? amount, RentPeriod? rentPeriod, bool isNegotiable)
    {
        Amount = amount;
        RentPeriod = rentPeriod;
        IsNegotiable = isNegotiable;
    }

    public Money? Amount { get; }

    /// <summary>What a rent is paid for; <c>null</c> for a sale, or where the publisher did not say (ADR-0224).</summary>
    public RentPeriod? RentPeriod { get; }

    /// <summary>Whether the publisher would take less; never with a price on request (ADR-0242).</summary>
    public bool IsNegotiable { get; }

    public bool IsOnRequest => Amount is null;

    public static ListingPrice Known(Money amount, RentPeriod? rentPeriod = null, bool isNegotiable = false)
    {
        if (amount.Amount < 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), amount.Amount, "Listing price cannot be negative.");

        if (rentPeriod is { } period && !Enum.IsDefined(period))
            throw new ArgumentOutOfRangeException(nameof(rentPeriod), rentPeriod, "Unsupported rent period.");

        return new ListingPrice(amount, rentPeriod, isNegotiable);
    }

    public static ListingPrice OnRequest() => new(null, null, false);

    /// <summary>Whether the same is asked for the same period. Being negotiable is not another price (ADR-0258).</summary>
    public bool AsksTheSameAs(ListingPrice? other) =>
        other is not null && Equals(Amount, other.Amount) && RentPeriod == other.RentPeriod;

    internal ListingPrice WithoutRentPeriod() => RentPeriod is null ? this : new(Amount, null, IsNegotiable);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return RentPeriod;
        yield return IsNegotiable;
        yield return IsOnRequest;
    }
}
