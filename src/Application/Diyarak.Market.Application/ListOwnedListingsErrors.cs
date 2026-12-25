using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application;

public static class ListOwnedListingsErrors
{
    public static Error InvalidActorIdentifier { get; } =
        Error.Validation(
            "market.listing.invalid_actor_id",
            "The actor user identifier must be a non-empty GUID.");

    public static Error InvalidPagination { get; } =
        Error.Validation(
            "market.listing.invalid_pagination",
            "The management Listing page must be positive and pageSize must be between 1 and 100.");

    public static Error InvalidFilter { get; } =
        Error.Validation(
            "market.listing.invalid_filter",
            "The status must be a Listing status, and the text at most 100 characters long.");
}
