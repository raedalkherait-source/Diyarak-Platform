using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application;

public static class CreateListingErrors
{
    public static Error InvalidPropertyIdentifier { get; } =
        Error.Validation(
            "market.listing.invalid_property_id",
            "The Property identifier must be a non-empty GUID.");

    public static Error InvalidListingIdentifier { get; } =
        Error.Validation(
            "market.listing.invalid_listing_id",
            "The Listing identifier must be a non-empty GUID when it is sent.");

    public static Error InvalidActorIdentifier { get; } =
        Error.Validation(
            "market.listing.invalid_actor_id",
            "The actor user identifier must be a non-empty GUID.");

    public static Error PropertyNotFound { get; } =
        Error.Conflict(
            "market.listing.property_not_found",
            "The referenced Property is unavailable for Listing creation.");

    public static Error IdentifierTaken { get; } =
        Error.Conflict(
            "market.listing.identifier_taken",
            "A Listing with this identifier already exists.");
}
