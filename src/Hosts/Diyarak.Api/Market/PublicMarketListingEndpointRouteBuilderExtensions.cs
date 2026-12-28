using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Diyarak.Market.Application.Agencies;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Market;

public static class PublicMarketListingEndpointRouteBuilderExtensions
{
    private const int MaximumTextLength = 100;

    private const string PublicListingsPath = "/api/market/public/listings";

    /// <summary>The values of <c>sort</c> (ADR-0211).</summary>
    private static readonly FrozenDictionary<string, PublishedListingOrder> Orders = new Dictionary<string, PublishedListingOrder>(StringComparer.Ordinal)
    {
        ["newest"] = PublishedListingOrder.Newest,
        ["price_asc"] = PublishedListingOrder.PriceAscending,
        ["price_desc"] = PublishedListingOrder.PriceDescending,
        ["area_desc"] = PublishedListingOrder.LargestArea,
        ["meter_price_asc"] = PublishedListingOrder.SquareMeterPriceAscending,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly string[] PublicReadMethods =
    [
        HttpMethods.Get,
        HttpMethods.Head,
    ];

    public static IEndpointRouteBuilder MapPublicMarketListingEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapMethods(
                PublicListingsPath,
                PublicReadMethods,
                ListPublishedListingsAsync)
            .AllowAnonymous()
            .WithTags("Public Listings").WithSummary("Search published listings").WithName("SearchPublicListings");

        endpoints
            .MapMethods(
                $"{PublicListingsPath}/{{listingId}}",
                PublicReadMethods,
                GetPublishedListingAsync)
            .AllowAnonymous()
            .WithTags("Public Listings").WithSummary("Get a published listing").WithName("GetPublicListing");

        endpoints
            .MapGet($"{PublicListingsPath}/{{listingId}}/closure", GetClosureAsync)
            .AllowAnonymous()
            .WithTags("Public Listings").WithSummary("Get whether a listing was sold or rented in the last 90 days").WithName("GetPublicListingClosure");

        return endpoints;
    }

    internal static async Task<IResult> ListPublishedListingsAsync(
        ListPublishedListingsUseCase useCase,
        IAgencyRepository agencies,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        SuppressResponseBodyForHead(httpContext);

        if (!TryParsePagination(
                httpContext.Request.Query,
                out int page,
                out int pageSize))
        {
            return ToProblemDetails(
                ListPublishedListingsErrors.InvalidPagination,
                httpContext);
        }
        if (!TryParseSearchCriteria(
                httpContext.Request.Query,
                out PublishedListingSearchCriteria? criteria))
        {
            return ToProblemDetails(
                ListPublishedListingsErrors.InvalidSearchCriteria,
                httpContext);
        }

        Result<PublishedListingPage> result =
            await useCase.ExecuteAsync(
                page,
                pageSize,
                criteria,
                cancellationToken);

        if (!result.IsSuccess)
            return ToProblemDetails(result.Error, httpContext);

        SetRevalidationCachePolicy(httpContext.Response);
        MarketPaginationLinkHeader.Set(
            httpContext.Response,
            PublicListingsPath,
            result.Value.Page,
            result.Value.PageSize,
            result.Value.HasMore,
            httpContext.Request.Query);

        IReadOnlyDictionary<Guid, Agency> agencyByPublisher = await agencies.FindByOwnersAsync(
            [.. result.Value.Items.Select(item => item.Listing.PublisherUserId)],
            cancellationToken);

        string entityTag =
            PublicMarketListingEntityTag.Create(result.Value, agencyByPublisher);

        httpContext.Response.Headers["ETag"] = entityTag;

        if (PublicMarketListingEntityTag.MatchesIfNoneMatch(
                httpContext.Request.Headers,
                entityTag))
        {
            return Results.StatusCode(
                StatusCodes.Status304NotModified);
        }

        if (HttpMethods.IsHead(httpContext.Request.Method))
            return Results.Ok();

        PublicMarketListingResponse[] items = result.Value.Items
            .Select(item => ToResponse(item, agencyByPublisher.GetValueOrDefault(item.Listing.PublisherUserId)))
            .ToArray();

        return Results.Ok(
            new PublicMarketListingPageResponse(
                items,
                result.Value.Page,
                result.Value.PageSize,
                result.Value.HasMore));
    }

    internal static async Task<IResult> GetPublishedListingAsync(
        string listingId,
        GetPublishedListingUseCase useCase,
        IAgencyRepository agencies,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        SuppressResponseBodyForHead(httpContext);

        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            parsedListingId == Guid.Empty)
        {
            return ToProblemDetails(
                GetListingErrors.InvalidIdentifier,
                httpContext);
        }

        Result<PublishedListingProjection> result = await useCase.ExecuteAsync(
            parsedListingId,
            cancellationToken);

        if (!result.IsSuccess)
            return ToProblemDetails(result.Error, httpContext);

        SetRevalidationCachePolicy(httpContext.Response);

        // An agency that visitors do not see is left out; the listing stays its publisher's (ADR-0196, ADR-0203).
        Agency? agency = await agencies.FindByOwnerAsync(result.Value.Listing.PublisherUserId, cancellationToken) is { IsPublic: true } found
            ? found
            : null;

        string entityTag =
            PublicMarketListingEntityTag.Create(result.Value, agency);

        httpContext.Response.Headers["ETag"] = entityTag;

        if (PublicMarketListingEntityTag.MatchesIfNoneMatch(
                httpContext.Request.Headers,
                entityTag))
        {
            return Results.StatusCode(
                StatusCodes.Status304NotModified);
        }

        if (HttpMethods.IsHead(httpContext.Request.Method))
            return Results.Ok();

        return Results.Ok(ToResponse(result.Value, agency) with
        {
            Description = result.Value.Listing.Description?.Value,
            PublishedAt = result.Value.Listing.PublishedAt,
            UpdatedAt = result.Value.Listing.ConfirmedAt,
        });
    }

    internal static async Task<IResult> GetClosureAsync(
        string listingId,
        GetListingClosureUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId))
            return ToProblemDetails(GetListingErrors.InvalidIdentifier, httpContext);

        Result<ListingClosureProjection> result = await useCase.ExecuteAsync(parsedListingId, cancellationToken);

        if (!result.IsSuccess)
            return ToProblemDetails(result.Error, httpContext);

        SetRevalidationCachePolicy(httpContext.Response);

        ListingClosureProjection closure = result.Value;
        return Results.Ok(new PublicListingClosureResponse(
            closure.ListingId,
            closure.Reason.ToString(),
            closure.TransactionIntent.ToString(),
            closure.PropertyCategory.ToString(),
            closure.CommercialSubtype?.ToString(),
            closure.Governorate?.ToString()));
    }

    internal static bool TryParseSearchCriteria(
        IQueryCollection query,
        out PublishedListingSearchCriteria? criteria)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!TryParseRepeatedEnumValues(
                query,
                "transactionIntent",
                out IReadOnlyCollection<Diyarak.Market.Listing.TransactionIntent>?
                    transactionIntents))
        {
            return Fail(out criteria);
        }

        if (!TryParseRepeatedEnumValues(
                query,
                "propertyCategory",
                out IReadOnlyCollection<Diyarak.Market.Property.PropertyCategory>?
                    categories))
        {
            return Fail(out criteria);
        }

        if (!TryParseRepeatedEnumValues(
                query,
                "commercialSubtype",
                out IReadOnlyCollection<Diyarak.Market.Property.CommercialPropertySubtype>?
                    commercialSubtypes))
        {
            return Fail(out criteria);
        }

        string? city = null;

        if (query.TryGetValue("city", out var cityValues))
        {
            if (cityValues.Count != 1 ||
                string.IsNullOrWhiteSpace(cityValues[0]))
            {
                return Fail(out criteria);
            }

            city = cityValues[0]!.Trim();
        }

        string? postalCode = null;

        if (query.TryGetValue("postalCode", out var postalCodeValues))
        {
            if (postalCodeValues.Count != 1 ||
                string.IsNullOrWhiteSpace(postalCodeValues[0]))
            {
                return Fail(out criteria);
            }

            postalCode = postalCodeValues[0]!.Trim();
        }

        if (!TryParseRepeatedEnumValues(
                query,
                "governorate",
                out IReadOnlyCollection<Diyarak.Market.Property.SyrianGovernorate>?
                    governorates))
        {
            return Fail(out criteria);
        }

        string? district = null;

        if (query.TryGetValue("district", out var districtValues))
        {
            if (districtValues.Count != 1 ||
                string.IsNullOrWhiteSpace(districtValues[0]))
            {
                return Fail(out criteria);
            }

            district = districtValues[0]!.Trim();
        }

        string? text = null;

        if (query.TryGetValue("q", out var textValues))
        {
            if (textValues.Count != 1 ||
                string.IsNullOrWhiteSpace(textValues[0]) ||
                textValues[0]!.Trim().Length > MaximumTextLength)
            {
                return Fail(out criteria);
            }

            text = textValues[0]!.Trim();
        }

        decimal? priceMinimum = null;
        decimal? priceMaximum = null;
        Diyarak.Platform.Domain.Primitives.Currency? priceCurrency = null;
        bool hasPriceFilter = false;

        if (!TryParseOptionalDecimal(
                query,
                "priceMin",
                out priceMinimum,
                out bool hasPriceMinimum))
        {
            return Fail(out criteria);
        }

        hasPriceFilter = hasPriceFilter || hasPriceMinimum;

        if (!TryParseOptionalDecimal(
                query,
                "priceMax",
                out priceMaximum,
                out bool hasPriceMaximum))
        {
            return Fail(out criteria);
        }

        hasPriceFilter = hasPriceFilter || hasPriceMaximum;

        if (query.TryGetValue("priceCurrency", out var priceCurrencyValues))
        {
            if (priceCurrencyValues.Count != 1 ||
                string.IsNullOrWhiteSpace(priceCurrencyValues[0]) ||
                !Diyarak.Platform.Domain.Primitives.Currency.TryCreate(
                    priceCurrencyValues[0],
                    out priceCurrency))
            {
                return Fail(out criteria);
            }

            hasPriceFilter = true;
        }

        PublishedListingPriceSearchCriteria? price =
            hasPriceFilter
                ? new PublishedListingPriceSearchCriteria(
                    Minimum: priceMinimum,
                    Maximum: priceMaximum,
                    Currency: priceCurrency)
                : null;

        decimal? livingAreaMinimum = null;
        decimal? livingAreaMaximum = null;
        Diyarak.Platform.Domain.Primitives.AreaUnit? livingAreaUnit = null;
        bool hasLivingAreaFilter = false;

        if (!TryParseOptionalDecimal(
                query,
                "livingAreaMin",
                out livingAreaMinimum,
                out bool hasLivingAreaMinimum))
        {
            return Fail(out criteria);
        }

        hasLivingAreaFilter = hasLivingAreaFilter || hasLivingAreaMinimum;

        if (!TryParseOptionalDecimal(
                query,
                "livingAreaMax",
                out livingAreaMaximum,
                out bool hasLivingAreaMaximum))
        {
            return Fail(out criteria);
        }

        hasLivingAreaFilter = hasLivingAreaFilter || hasLivingAreaMaximum;

        if (query.TryGetValue("livingAreaUnit", out var livingAreaUnitValues))
        {
            if (livingAreaUnitValues.Count != 1 ||
                string.IsNullOrWhiteSpace(livingAreaUnitValues[0]) ||
                !Enum.TryParse(
                    livingAreaUnitValues[0],
                    ignoreCase: true,
                    out Diyarak.Platform.Domain.Primitives.AreaUnit parsedLivingAreaUnit) ||
                !Enum.IsDefined(parsedLivingAreaUnit))
            {
                return Fail(out criteria);
            }

            livingAreaUnit = parsedLivingAreaUnit;
            hasLivingAreaFilter = true;
        }

        PublishedAreaSearchCriteria? livingArea =
            hasLivingAreaFilter
                ? new PublishedAreaSearchCriteria(
                    Minimum: livingAreaMinimum,
                    Maximum: livingAreaMaximum,
                    Unit: livingAreaUnit)
                : null;

        decimal? totalRoomsMinimum = null;
        decimal? totalRoomsMaximum = null;
        bool hasTotalRoomsFilter = false;

        if (!TryParseOptionalDecimal(
                query,
                "totalRoomsMin",
                out totalRoomsMinimum,
                out bool hasTotalRoomsMinimum))
        {
            return Fail(out criteria);
        }

        hasTotalRoomsFilter = hasTotalRoomsFilter || hasTotalRoomsMinimum;

        if (!TryParseOptionalDecimal(
                query,
                "totalRoomsMax",
                out totalRoomsMaximum,
                out bool hasTotalRoomsMaximum))
        {
            return Fail(out criteria);
        }

        hasTotalRoomsFilter = hasTotalRoomsFilter || hasTotalRoomsMaximum;

        PublishedDecimalRange? totalRooms =
            hasTotalRoomsFilter
                ? new PublishedDecimalRange(
                    Minimum: totalRoomsMinimum,
                    Maximum: totalRoomsMaximum)
                : null;

        PublishedPropertyRoomSearchCriteria? rooms =
            totalRooms is null
                ? null
                : new PublishedPropertyRoomSearchCriteria(
                    TotalRooms: totalRooms);
        int? bedroomCountMinimum = null;
        int? bedroomCountMaximum = null;
        bool hasBedroomCountFilter = false;

        if (!TryParseOptionalInteger(
                query,
                "bedroomCountMin",
                out bedroomCountMinimum,
                out bool hasBedroomCountMinimum))
        {
            return Fail(out criteria);
        }

        hasBedroomCountFilter = hasBedroomCountFilter || hasBedroomCountMinimum;

        if (!TryParseOptionalInteger(
                query,
                "bedroomCountMax",
                out bedroomCountMaximum,
                out bool hasBedroomCountMaximum))
        {
            return Fail(out criteria);
        }

        hasBedroomCountFilter = hasBedroomCountFilter || hasBedroomCountMaximum;

        if (hasBedroomCountFilter)
        {
            rooms = rooms is null
                ? new PublishedPropertyRoomSearchCriteria(
                    BedroomCount: new PublishedIntegerRange(
                        Minimum: bedroomCountMinimum,
                        Maximum: bedroomCountMaximum))
                : rooms with
                {
                    BedroomCount = new PublishedIntegerRange(
                        Minimum: bedroomCountMinimum,
                        Maximum: bedroomCountMaximum)
                };
        }
        int? bathroomCountMinimum = null;
        int? bathroomCountMaximum = null;
        bool hasBathroomCountFilter = false;

        if (!TryParseOptionalInteger(
                query,
                "bathroomCountMin",
                out bathroomCountMinimum,
                out bool hasBathroomCountMinimum))
        {
            return Fail(out criteria);
        }

        hasBathroomCountFilter = hasBathroomCountFilter || hasBathroomCountMinimum;

        if (!TryParseOptionalInteger(
                query,
                "bathroomCountMax",
                out bathroomCountMaximum,
                out bool hasBathroomCountMaximum))
        {
            return Fail(out criteria);
        }

        hasBathroomCountFilter = hasBathroomCountFilter || hasBathroomCountMaximum;

        if (hasBathroomCountFilter)
        {
            rooms = rooms is null
                ? new PublishedPropertyRoomSearchCriteria(
                    BathroomCount: new PublishedIntegerRange(
                        Minimum: bathroomCountMinimum,
                        Maximum: bathroomCountMaximum))
                : rooms with
                {
                    BathroomCount = new PublishedIntegerRange(
                        Minimum: bathroomCountMinimum,
                        Maximum: bathroomCountMaximum)
                };
        }
        int? parkingSpaceCountMinimum = null;
        int? parkingSpaceCountMaximum = null;
        bool hasParkingSpaceCountFilter = false;

        if (!TryParseOptionalInteger(
                query,
                "parkingSpaceCountMin",
                out parkingSpaceCountMinimum,
                out bool hasParkingSpaceCountMinimum))
        {
            return Fail(out criteria);
        }

        hasParkingSpaceCountFilter = hasParkingSpaceCountFilter || hasParkingSpaceCountMinimum;

        if (!TryParseOptionalInteger(
                query,
                "parkingSpaceCountMax",
                out parkingSpaceCountMaximum,
                out bool hasParkingSpaceCountMaximum))
        {
            return Fail(out criteria);
        }

        hasParkingSpaceCountFilter = hasParkingSpaceCountFilter || hasParkingSpaceCountMaximum;

        PublishedIntegerRange? parkingSpaceCount =
            hasParkingSpaceCountFilter
                ? new PublishedIntegerRange(
                    Minimum: parkingSpaceCountMinimum,
                    Maximum: parkingSpaceCountMaximum)
                : null;
        int? constructionYearMinimum = null;
        int? constructionYearMaximum = null;
        bool hasConstructionYearFilter = false;

        if (!TryParseOptionalInteger(
                query,
                "constructionYearMin",
                out constructionYearMinimum,
                out bool hasConstructionYearMinimum))
        {
            return Fail(out criteria);
        }

        hasConstructionYearFilter = hasConstructionYearFilter || hasConstructionYearMinimum;

        if (!TryParseOptionalInteger(
                query,
                "constructionYearMax",
                out constructionYearMaximum,
                out bool hasConstructionYearMaximum))
        {
            return Fail(out criteria);
        }

        hasConstructionYearFilter = hasConstructionYearFilter || hasConstructionYearMaximum;

        PublishedIntegerRange? constructionYear =
            hasConstructionYearFilter
                ? new PublishedIntegerRange(
                    Minimum: constructionYearMinimum,
                    Maximum: constructionYearMaximum)
                : null;
        if (!TryParseRepeatedEnumValues(
                query,
                "furnishingQuality",
                out IReadOnlyCollection<Diyarak.Market.Property.FurnishingQuality>?
                    furnishingQualities))
        {
            return Fail(out criteria);
        }
        if (!TryParseRepeatedEnumValues(
                query,
                "propertyFeature",
                out IReadOnlyCollection<Diyarak.Market.Property.PropertyFeature>?
                    requiredFeatures))
        {
            return Fail(out criteria);
        }
        if (!TryParseRepeatedEnumValues(
                query,
                "legalTitleType",
                out IReadOnlyCollection<Diyarak.Market.Property.LegalTitleType>?
                    legalTitleTypes))
        {
            return Fail(out criteria);
        }
        if (!TryParseRepeatedEnumValues(
                query,
                "finishingLevel",
                out IReadOnlyCollection<Diyarak.Market.Property.FinishingLevel>?
                    finishingLevels))
        {
            return Fail(out criteria);
        }
        if (!TryParseOptionalInteger(
                query,
                "floorMin",
                out int? floorMinimum,
                out bool hasFloorMinimum) ||
            !TryParseOptionalInteger(
                query,
                "floorMax",
                out int? floorMaximum,
                out bool hasFloorMaximum))
        {
            return Fail(out criteria);
        }

        PublishedIntegerRange? floorNumber =
            hasFloorMinimum || hasFloorMaximum
                ? new PublishedIntegerRange(
                    Minimum: floorMinimum,
                    Maximum: floorMaximum)
                : null;
        PublishedMapArea? mapArea = null;

        if (query.TryGetValue("bbox", out var bboxValues))
        {
            if (bboxValues.Count != 1 || !TryParseMapArea(bboxValues[0], out mapArea))
                return Fail(out criteria);
        }

        DateOnly? availableBy = null;

        if (query.TryGetValue("availableBy", out var availableByValues))
        {
            if (availableByValues.Count != 1 ||
                !DateOnly.TryParseExact(
                    availableByValues[0],
                    "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,
                    out DateOnly day))
            {
                return Fail(out criteria);
            }

            availableBy = day;
        }

        // There is no search for prices that are not negotiable: a publisher who said nothing may still take less.
        bool onlyNegotiable = query.TryGetValue("negotiable", out var negotiableValues);
        if (onlyNegotiable && negotiableValues != "true")
            return Fail(out criteria);

        PublishedListingOrder order = PublishedListingOrder.Newest;
        if (query.TryGetValue("sort", out var sortValues) &&
            (sortValues.Count != 1 || sortValues[0] is not { } sort || !Orders.TryGetValue(sort, out order)))
        {
            return Fail(out criteria);
        }

        PublishedFeaturedListings featured = PublishedFeaturedListings.First;
        if (query.TryGetValue("featured", out var featuredValues))
        {
            switch (featuredValues.Count == 1 ? featuredValues[0] : null)
            {
                case "only":
                    featured = PublishedFeaturedListings.Only;
                    break;
                case "mixed":
                    featured = PublishedFeaturedListings.Mixed;
                    break;
                default:
                    return Fail(out criteria);
            }
        }

        if (order == PublishedListingOrder.Newest &&
            featured == PublishedFeaturedListings.First &&
            mapArea is null &&
            text is null &&
            availableBy is null &&
            !onlyNegotiable &&
            transactionIntents is null &&
            categories is null &&
            commercialSubtypes is null &&
            city is null &&
            postalCode is null &&
            governorates is null &&
            district is null &&
            legalTitleTypes is null &&
            finishingLevels is null &&
            floorNumber is null &&
            price is null &&
            livingArea is null &&
            rooms is null &&
            furnishingQualities is null &&
            requiredFeatures is null &&
            constructionYear is null &&
            parkingSpaceCount is null)
        {
            criteria = null;
            return true;
        }

        PublishedPropertyLocationSearchCriteria? location =
            city is null &&
            postalCode is null &&
            governorates is null &&
            district is null
                ? null
                : new PublishedPropertyLocationSearchCriteria(
                    City: city,
                    PostalCode: postalCode,
                    Governorates: governorates,
                    District: district);

        PublishedPropertySearchCriteria? property =
            categories is null &&
            commercialSubtypes is null &&
            location is null &&
            livingArea is null &&
            rooms is null &&
            furnishingQualities is null &&
            requiredFeatures is null &&
            constructionYear is null &&
            parkingSpaceCount is null &&
            legalTitleTypes is null &&
            finishingLevels is null &&
            floorNumber is null
                ? null
                : new PublishedPropertySearchCriteria(
                    Categories: categories,
                    CommercialSubtypes: commercialSubtypes,
                    Location: location,
                    LivingArea: livingArea,
                    Rooms: rooms,
                    FurnishingQualities: furnishingQualities,
                    RequiredFeatures: requiredFeatures,
                    ConstructionYear: constructionYear,
                    ParkingSpaceCount: parkingSpaceCount,
                    LegalTitleTypes: legalTitleTypes,
                    FinishingLevels: finishingLevels,
                    FloorNumber: floorNumber);

        criteria =
            new PublishedListingSearchCriteria(
                TransactionIntents: transactionIntents,
                Price: price,
                Property: property)
            {
                MapArea = mapArea,
                Text = text,
                AvailableBy = availableBy,
                OnlyNegotiable = onlyNegotiable,
                Order = order,
                Featured = featured,
            };

        return true;
    }

    /// <summary>Parses <c>bbox=south,west,north,east</c> in decimal degrees.</summary>
    internal static bool TryParseMapArea(string? value, out PublishedMapArea? area)
    {
        area = null;
        string[] parts = (value ?? string.Empty).Split(',');
        if (parts.Length != 4)
            return false;

        var numbers = new double[4];
        for (int index = 0; index < 4; index++)
        {
            if (!double.TryParse(parts[index], System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out numbers[index]))
                return false;
        }

        var candidate = new PublishedMapArea(numbers[0], numbers[1], numbers[2], numbers[3]);
        if (!candidate.IsValid)
            return false;

        area = candidate;
        return true;
    }
    private static bool TryParseOptionalInteger(
        IQueryCollection query,
        string name,
        out int? value,
        out bool isPresent)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        value = null;
        isPresent = false;

        if (!query.TryGetValue(name, out var rawValues))
            return true;

        if (rawValues.Count != 1 ||
            string.IsNullOrWhiteSpace(rawValues[0]) ||
            !int.TryParse(
                rawValues[0],
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out int parsedValue))
        {
            return false;
        }

        value = parsedValue;
        isPresent = true;
        return true;
    }
    private static bool TryParseOptionalDecimal(
        IQueryCollection query,
        string name,
        out decimal? value,
        out bool isPresent)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        value = null;
        isPresent = false;

        if (!query.TryGetValue(name, out var rawValues))
            return true;

        if (rawValues.Count != 1 ||
            string.IsNullOrWhiteSpace(rawValues[0]) ||
            !decimal.TryParse(
                rawValues[0],
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out decimal parsedValue))
        {
            return false;
        }

        value = parsedValue;
        isPresent = true;
        return true;
    }
    private static bool TryParseRepeatedEnumValues<TEnum>(
        IQueryCollection query,
        string name,
        out IReadOnlyCollection<TEnum>? values)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        values = null;

        if (!query.TryGetValue(name, out var rawValues))
            return true;

        if (rawValues.Count == 0)
            return false;

        var parsedValues = new List<TEnum>(rawValues.Count);

        foreach (string? value in rawValues)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !Enum.TryParse(
                    value,
                    ignoreCase: true,
                    out TEnum parsedValue) ||
                !Enum.IsDefined(parsedValue))
            {
                return false;
            }

            parsedValues.Add(parsedValue);
        }

        values = parsedValues;
        return true;
    }
    private static bool Fail(
        out PublishedListingSearchCriteria? criteria)
    {
        criteria = null;
        return false;
    }
    private static bool TryParsePagination(
        IQueryCollection query,
        out int page,
        out int pageSize) =>
        PaginationParser.TryParse(
            query,
            ListPublishedListingsUseCase.DefaultPage,
            ListPublishedListingsUseCase.DefaultPageSize,
            ListPublishedListingsUseCase.MaximumPageSize,
            out page,
            out pageSize);

    internal static PublicMarketListingResponse ToResponse(
        PublishedListingProjection projection) =>
        ToResponse(projection, agency: null);

    internal static PublicMarketListingResponse ToResponse(
        PublishedListingProjection projection,
        Agency? agency)
    {
        ArgumentNullException.ThrowIfNull(projection);

        MarketListing listing = projection.Listing;
        MarketProperty property = projection.Property;

        if (listing.Context is not { } context ||
            listing.Headline is not { } headline ||
            listing.Price is not { } price)
        {
            throw new InvalidOperationException(
                "A published Listing must contain context, headline, and price.");
        }

        return new PublicMarketListingResponse(
            listing.Id,
            new PublicMarketListingContextResponse(
                context.PublishingRole.ToString(),
                context.TransactionIntent.ToString()),
            headline.Value,
            ToPriceResponse(price),
            ToPropertyResponse(property),
            listing.AvailableFromDate?.Value,
            [.. projection.Photos
                .OrderBy(photo => photo.Position)
                .Select(MarketListingPhotoEndpointRouteBuilderExtensions.ToPublicResponse)],
            listing.Contact is { } contact
                ? new PublicMarketListingContactOptionsResponse(contact.AllowCalls, contact.AllowWhatsApp)
                : null,
            agency is null ? null : new PublicListingAgencyResponse(agency.Id, agency.Name, agency.IsVerified),
            projection.IsFeatured);
    }

    internal static PublicMarketListingPriceResponse ToPriceResponse(Diyarak.Market.Listing.ListingPrice price) =>
        new(price.IsOnRequest, price.Amount?.Amount, price.Amount?.Currency.Code, price.RentPeriod?.ToString(), price.IsNegotiable);

    private static PublicMarketListingPropertyResponse ToPropertyResponse(
        MarketProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);

        PublicMarketListingAreaResponse? livingArea =
            property.LivingArea is { } area
                ? new PublicMarketListingAreaResponse(
                    area.Value,
                    area.Unit.ToString())
                : null;

        return new PublicMarketListingPropertyResponse(
            property.Category.ToString(),
            new PublicMarketListingPropertyLocationResponse(
                property.Address.City,
                property.Address.PostalCode,
                property.Address.Governorate?.ToString(),
                property.Address.District,
                PublicApproximateLocation.From(property.Address.Location)),
            livingArea,
            property.TotalRooms,
            property.BedroomCount,
            property.BathroomCount,
            property.FurnishingQuality?.ToString(),
            property.Features
                .Select(static feature => feature.ToString())
                .ToArray(),
            property.ConstructionYear,
            property.CommercialSubtype?.ToString(),
            property.ParkingSpaceCount,
            property.LegalTitleType?.ToString(),
            property.FinishingLevel?.ToString(),
            property.FloorNumber,
            property.BuildingFloorCount);
    }

    private static IResult ToProblemDetails(
        Error error,
        HttpContext httpContext)
    {
        SetErrorCachePolicy(httpContext.Response);
        return ErrorResultMapper.ToProblemResult(error, httpContext);
    }


    private static void SuppressResponseBodyForHead(
        HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (HttpMethods.IsHead(httpContext.Request.Method))
            httpContext.Response.Body = System.IO.Stream.Null;
    }

    private static void SetRevalidationCachePolicy(
        HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers["Cache-Control"] = "public, no-cache";
    }

    private static void SetErrorCachePolicy(
        HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers["Cache-Control"] = "no-store";
    }

    internal sealed record PublicMarketListingPageResponse(
        PublicMarketListingResponse[] Items,
        int Page,
        int PageSize,
        bool HasMore);

    internal sealed record PublicMarketListingResponse(
        Guid ListingId,
        PublicMarketListingContextResponse Context,
        string Headline,
        PublicMarketListingPriceResponse Price,
        PublicMarketListingPropertyResponse Property,
        DateOnly? AvailableFromDate,
        MarketListingPhotoEndpointRouteBuilderExtensions.PublicListingPhotoResponse[] Photos,
        PublicMarketListingContactOptionsResponse? Contact,
        PublicListingAgencyResponse? Agency = null,
        bool Featured = false)
    {
        /// <summary>Only in the answer about one listing, so that lists stay small (ADR-0218).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Description { get; init; }

        /// <summary>When it was published, also only in the answer about one listing (ADR-0225).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTimeOffset? PublishedAt { get; init; }

        /// <summary>When it was last confirmed, edited or made public again (ADR-0110).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTimeOffset? UpdatedAt { get; init; }

        /// <summary>In the list of saved listings, the price when it was saved if it is another one now (ADR-0226).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PublicMarketListingPriceResponse? SavedPrice { get; init; }
    }

    /// <summary>What stays public of a sold or rented listing (ADR-0113).</summary>
    internal sealed record PublicListingClosureResponse(
        Guid ListingId,
        string Reason,
        string TransactionIntent,
        string PropertyCategory,
        string? CommercialSubtype,
        string? Governorate);

    /// <summary>The publishing agency, when the publisher has one (ADR-0068).</summary>
    internal sealed record PublicListingAgencyResponse(
        Guid AgencyId,
        string Name,
        bool Verified);

    /// <summary>Which channels exist; the number itself is only returned by the contact route.</summary>
    internal sealed record PublicMarketListingContactOptionsResponse(
        bool AllowCalls,
        bool AllowWhatsApp);

    internal sealed record PublicMarketListingContextResponse(
        string PublishingRole,
        string TransactionIntent);

    internal sealed record PublicMarketListingPriceResponse(
        bool IsOnRequest,
        decimal? Amount,
        string? Currency,
        string? RentPeriod,
        bool IsNegotiable);

    internal sealed record PublicMarketListingPropertyResponse(
        string Category,
        PublicMarketListingPropertyLocationResponse Location,
        PublicMarketListingAreaResponse? LivingArea,
        decimal? TotalRooms,
        int? BedroomCount,
        int? BathroomCount,
        string? FurnishingQuality,
        string[] Features,
        int? ConstructionYear,
        string? CommercialSubtype,
        int? ParkingSpaceCount,
        string? LegalTitleType,
        string? FinishingLevel,
        int? FloorNumber,
        int? BuildingFloorCount);

    internal sealed record PublicMarketListingPropertyLocationResponse(
        string City,
        string? PostalCode,
        string? Governorate,
        string? District,
        PublicApproximateLocation? Approximate);

    internal sealed record PublicMarketListingAreaResponse(
        decimal Value,
        string Unit);
}
