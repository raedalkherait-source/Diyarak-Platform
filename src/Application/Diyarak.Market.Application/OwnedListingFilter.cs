using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

/// <summary>Which of their listings an owner asks for (ADR-0129): all by default.</summary>
/// <param name="Status">Only listings with this status.</param>
/// <param name="Text">Only listings whose headline, district or city contains all of these words, in any spelling.</param>
public sealed record OwnedListingFilter(ListingStatus? Status = null, string? Text = null)
{
    private readonly string[] _words = PlaceName.Words(Text);

    public bool HasText => _words.Length > 0;

    public bool Matches(ListingStatus status, string? headline, IEnumerable<string>? placeWords)
    {
        if (Status is { } wanted && status != wanted)
            return false;

        if (!HasText)
            return true;

        string text = string.Join(' ', [.. PlaceName.SearchWords(headline), .. placeWords ?? []]);
        return Array.TrueForAll(_words, word => text.Contains(word, StringComparison.Ordinal));
    }
}

/// <summary>Some of the listings that match, how many match, and how many the owner has of each status.</summary>
public sealed record OwnedListingSlice(
    IReadOnlyList<MarketListing> Items,
    int Total,
    IReadOnlyDictionary<ListingStatus, int> StatusCounts);
