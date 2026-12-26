using Diyarak.Market.Listing;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

/// <summary>
/// One page of an owner's listings, with how many match the filter on all pages, and how many listings
/// the owner has of each status: all of them, and those that the text finds.
/// </summary>
public sealed record OwnedListingPage(
    IReadOnlyList<MarketListing> Items,
    int Page,
    int PageSize,
    bool HasMore,
    int Total,
    IReadOnlyDictionary<ListingStatus, int> StatusCounts,
    IReadOnlyDictionary<ListingStatus, int> FoundCounts);
