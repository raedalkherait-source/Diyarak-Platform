using Diyarak.Market.Application;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlPublishedListingQuery
    : IPublishedListingQuery
{
    private readonly PlatformDbContext _context;
    private readonly TimeProvider _timeProvider;

    public PostgreSqlPublishedListingQuery(
        PlatformDbContext context,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<PublishedListingProjection>> ListPageAsync(
        int skip,
        int take,
        PublishedListingSearchCriteria? criteria = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        PublishedListingOrder order = criteria?.Order ?? PublishedListingOrder.Newest;

        IQueryable<MarketListingRecord> listings =
            BuildQuery(criteria)
                .Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property);

        IQueryable<Guid> promoted =
            _context.MarketListingPromotions
                .Where(promotion => promotion.StartsAt <= now && promotion.EndsAt > now)
                .Select(promotion => promotion.ListingId);

        if (criteria?.Featured == PublishedFeaturedListings.Mixed)
        {
            List<PublishedListingProjection> mixed =
                await LoadPageAsync(listings, order, skip, take, isFeatured: false, cancellationToken);
            Guid[] found = [.. mixed.Select(item => item.Listing.Id)];
            HashSet<Guid> marked = await promoted.Where(id => found.Contains(id)).ToHashSetAsync(cancellationToken);
            return [.. mixed.Select(item => item with { IsFeatured = marked.Contains(item.Listing.Id) })];
        }

        IQueryable<MarketListingRecord> featured = listings.Where(listing => promoted.Any(id => id == listing.Id));
        IQueryable<MarketListingRecord> regular = listings.Where(listing => !promoted.Any(id => id == listing.Id));

        // Featured listings come first (ADR-0071), then the chosen order; the id keeps paging stable (ADR-0066).
        // Sorting on the featured flag itself makes PostgreSQL join and sort every published listing,
        // so the two parts are paged separately: the small featured set first, then the rest read
        // in order from the (status, first_published_at DESC, id) index.
        List<PublishedListingProjection> page =
            await LoadPageAsync(featured, order, skip, take, isFeatured: true, cancellationToken);

        if (page.Count == take || criteria?.Featured == PublishedFeaturedListings.Only)
            return page;

        int featuredTotal =
            page.Count > 0 || skip == 0
                ? skip + page.Count
                : await JoinProperties(featured).CountAsync(cancellationToken);

        page.AddRange(
            await LoadPageAsync(
                regular,
                order,
                Math.Max(0, skip - featuredTotal),
                take - page.Count,
                isFeatured: false,
                cancellationToken));

        return page;
    }

    public Task<int> CountAsync(
        PublishedListingSearchCriteria? criteria,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        // Counts in the database instead of loading up to `limit` listings with their properties.
        return JoinProperties(
                BuildQuery(criteria)
                    .Where(
                        listing =>
                            listing.SubjectType ==
                            MarketListingSubjectTypes.Property))
            .Take(limit)
            .CountAsync(cancellationToken);
    }

    private IQueryable<ListingWithProperty> JoinProperties(
        IQueryable<MarketListingRecord> listings) =>
        listings.Join(
            _context.MarketProperties.AsNoTracking(),
            listing => listing.SubjectId,
            property => property.Id,
            (listing, property) => new ListingWithProperty
            {
                Listing = listing,
                Property = property,
                // The factors of Area.ConvertTo, which the database cannot call.
                SquareMeters = property.LivingAreaValue *
                    (property.LivingAreaUnit == (int)AreaUnit.SquareFoot ? 0.09290304m
                        : property.LivingAreaUnit == (int)AreaUnit.Hectare ? 10_000m
                        : property.LivingAreaUnit == (int)AreaUnit.Dunum ? 1_000m
                        : 1m),
            });

    private async Task<List<PublishedListingProjection>> LoadPageAsync(
        IQueryable<MarketListingRecord> listings,
        PublishedListingOrder order,
        int skip,
        int take,
        bool isFeatured,
        CancellationToken cancellationToken)
    {
        List<ListingWithProperty> records =
            await Sort(JoinProperties(listings), order)
                .ThenBy(pair => pair.Listing.Id)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken);

        return records
            .Select(
                pair => new PublishedListingProjection(
                    MarketListingRecordMapper.ToDomain(pair.Listing),
                    MarketPropertyRecordMapper.ToDomain(pair.Property))
                {
                    IsFeatured = isFeatured,
                })
            .ToList();
    }

    private static IOrderedQueryable<ListingWithProperty> Sort(IQueryable<ListingWithProperty> listings, PublishedListingOrder order)
    {
        IOrderedQueryable<ListingWithProperty> sorted;
        switch (order)
        {
            case PublishedListingOrder.PriceAscending:
                sorted = ByCurrency(listings).ThenBy(pair => pair.Listing.PriceCompared);
                break;
            case PublishedListingOrder.PriceDescending:
                sorted = ByCurrency(listings).ThenByDescending(pair => pair.Listing.PriceCompared);
                break;
            case PublishedListingOrder.LargestArea:
                sorted = listings
                    .OrderBy(pair => pair.SquareMeters == null ? 1 : 0)
                    .ThenByDescending(pair => pair.SquareMeters);
                break;
            case PublishedListingOrder.SquareMeterPriceAscending:
                // Smaller areas are most likely mistyped, as in the price report; one of zero could not be divided by.
                sorted = listings
                    .OrderBy(pair => pair.Listing.PriceIsOnRequest == false && pair.Listing.PriceAmount != null &&
                        pair.SquareMeters >= PostgreSqlAreaPriceReportQuery.MinimumSquareMeters
                        ? (pair.Listing.PriceCurrency == "USD" ? 0 : 1)
                        : 2)
                    .ThenBy(pair => pair.Listing.PriceCurrency)
                    .ThenBy(pair => pair.SquareMeters >= PostgreSqlAreaPriceReportQuery.MinimumSquareMeters
                        ? pair.Listing.PriceCompared / pair.SquareMeters
                        : null);
                break;
            default:
                return listings.OrderByDescending(pair => pair.Listing.FirstPublishedAt);
        }

        return sorted.ThenByDescending(pair => pair.Listing.FirstPublishedAt);
    }

    /// <summary>Listings with a stated price first, those in US dollars before those in each other currency.</summary>
    private static IOrderedQueryable<ListingWithProperty> ByCurrency(IQueryable<ListingWithProperty> listings) =>
        listings
            .OrderBy(pair => pair.Listing.PriceIsOnRequest == false && pair.Listing.PriceAmount != null
                ? (pair.Listing.PriceCurrency == "USD" ? 0 : 1)
                : 2)
            .ThenBy(pair => pair.Listing.PriceCurrency);

    // A member-initialised type (not a positional record) so EF Core can translate ordering on its members.
    private sealed class ListingWithProperty
    {
        public required MarketListingRecord Listing { get; init; }

        public required MarketPropertyRecord Property { get; init; }

        /// <summary>The living area in square metres.</summary>
        public decimal? SquareMeters { get; init; }
    }

    internal IQueryable<MarketListingRecord> BuildQuery(
        PublishedListingSearchCriteria? criteria)
    {
        IQueryable<MarketListingRecord> query =
            _context.MarketListings
                .AsNoTracking()
                .Where(
                    listing =>
                        listing.Status ==
                        (int)ListingStatus.Published);

        if (criteria?.MapArea is { } area)
        {
            const double grid = PublishedMapArea.GridDegrees;
            double south = area.South, west = area.West, north = area.North, east = area.East;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType == MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.Latitude.HasValue &&
                                property.Longitude.HasValue &&
                                Math.Round(property.Latitude.Value / grid) * grid >= south &&
                                Math.Round(property.Latitude.Value / grid) * grid <= north &&
                                Math.Round(property.Longitude.Value / grid) * grid >= west &&
                                Math.Round(property.Longitude.Value / grid) * grid <= east));
        }

        if (criteria?.PublisherUserId is { } publisherUserId)
            query = query.Where(listing => listing.PublisherUserId == publisherUserId);

        if (criteria?.Text is { } text)
        {
            string[] words = ListingWords.Searched(text);

            // Without a letter or digit there is nothing to find.
            query = words.Length == 0
                ? query.Where(listing => false)
                : words.Aggregate(query, (found, word) => found.Where(listing => listing.TextWords.Contains(word)));
        }

        if (criteria?.AvailableBy is { } availableBy)
        {
            // Of a search saved long ago, whose day has passed: what is free by now is still wanted.
            DateOnly today = StatisticsCalendar.Today(_timeProvider.GetUtcNow());
            DateOnly lastDay = availableBy > today ? availableBy : today;
            query = query.Where(listing => listing.AvailableFromDate == null || listing.AvailableFromDate <= lastDay);
        }

        if (criteria?.PublishedAfter is { } publishedAfter)
        {
            query =
                query.Where(
                    listing =>
                        listing.FirstPublishedAt.HasValue &&
                        listing.FirstPublishedAt.Value > publishedAfter);
        }

        if (criteria?.TransactionIntents is { Count: > 0 } transactionIntents)
        {
            int[] intentValues =
                transactionIntents
                    .Select(intent => (int)intent)
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.TransactionIntent.HasValue &&
                        intentValues.Contains(listing.TransactionIntent.Value));
        }

        if (criteria?.Price is
            {
                Currency: not null,
            } price)
        {
            decimal? minimum = price.Minimum;
            decimal? maximum = price.Maximum;
            string currencyCode = price.Currency.Code;

            query =
                query.Where(
                    listing =>
                        listing.PriceIsOnRequest == false &&
                        listing.PriceCompared.HasValue &&
                        listing.PriceCurrency == currencyCode &&
                        (!minimum.HasValue ||
                         listing.PriceCompared.Value >= minimum.Value) &&
                        (!maximum.HasValue ||
                         listing.PriceCompared.Value <= maximum.Value));
        }

        if (criteria?.Property?.Categories is { Count: > 0 } categories)
        {
            int[] categoryValues =
                categories
                    .Select(category => (int)category)
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                categoryValues.Contains(property.Category)));
        }

        if (criteria?.Property?.CommercialSubtypes is
            { Count: > 0 } commercialSubtypes)
        {
            int[] subtypeValues =
                commercialSubtypes
                    .Select(subtype => (int)subtype)
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.Category ==
                                (int)Diyarak.Market.Property.PropertyCategory.CommercialProperty &&
                                property.CommercialSubtype.HasValue &&
                                subtypeValues.Contains(
                                    property.CommercialSubtype.Value)));
        }

        if (criteria?.Property?.Location is { City: not null } location)
        {
            string cityPattern =
                EscapeLikePattern(location.City);

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                EF.Functions.ILike(
                                    property.City,
                                    cityPattern,
                                    @"\")));
        }

        if (criteria?.Property?.Location is
            { PostalCode: not null } postalLocation)
        {
            string postalCodePattern =
                EscapeLikePattern(postalLocation.PostalCode);

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.PostalCode != null &&
                                EF.Functions.ILike(
                                    property.PostalCode,
                                    postalCodePattern,
                                    @"\")));
        }

        if (criteria?.Property?.Location?.Governorates is
            { Count: > 0 } governorates)
        {
            int[] governorateValues =
                governorates
                    .Select(governorate => (int)governorate)
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.Governorate.HasValue &&
                                governorateValues.Contains(
                                    property.Governorate.Value)));
        }

        if (criteria?.Property?.Location is
            { District: not null } districtLocation)
        {
            IQueryable<Guid> found = PropertiesInPlace(districtLocation.District);

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        found.Contains(listing.SubjectId));
        }

        if (criteria?.Property?.LegalTitleTypes is
            { Count: > 0 } legalTitleTypes)
        {
            int[] legalTitleValues =
                legalTitleTypes
                    .Select(title => (int)title)
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.LegalTitleType.HasValue &&
                                legalTitleValues.Contains(
                                    property.LegalTitleType.Value)));
        }

        if (criteria?.Property?.FinishingLevels is
            { Count: > 0 } finishingLevels)
        {
            int[] finishingValues =
                finishingLevels
                    .Select(level => (int)level)
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.FinishingLevel.HasValue &&
                                finishingValues.Contains(
                                    property.FinishingLevel.Value)));
        }

        if (criteria?.Property?.FloorNumber is { } floorRange)
        {
            int? minimumFloor = floorRange.Minimum;
            int? maximumFloor = floorRange.Maximum;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.FloorNumber.HasValue &&
                                (!minimumFloor.HasValue ||
                                 property.FloorNumber.Value >= minimumFloor.Value) &&
                                (!maximumFloor.HasValue ||
                                 property.FloorNumber.Value <= maximumFloor.Value)));
        }
        if (criteria?.Property?.LivingArea is
            { Unit: not null } livingArea)
        {
            decimal? minimumSquareMeters =
                livingArea.Minimum.HasValue
                    ? new Area(
                        livingArea.Minimum.Value,
                        livingArea.Unit.Value)
                        .ConvertTo(AreaUnit.SquareMeter)
                        .Value
                    : null;

            decimal? maximumSquareMeters =
                livingArea.Maximum.HasValue
                    ? new Area(
                        livingArea.Maximum.Value,
                        livingArea.Unit.Value)
                        .ConvertTo(AreaUnit.SquareMeter)
                        .Value
                    : null;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.LivingAreaValue.HasValue &&
                                property.LivingAreaUnit.HasValue &&
                                (
                                    property.LivingAreaUnit.Value ==
                                    (int)AreaUnit.SquareMeter
                                        ? property.LivingAreaValue.Value
                                        : property.LivingAreaUnit.Value ==
                                          (int)AreaUnit.SquareFoot
                                            ? property.LivingAreaValue.Value *
                                              0.09290304m
                                            : property.LivingAreaUnit.Value ==
                                              (int)AreaUnit.Hectare
                                                ? property.LivingAreaValue.Value *
                                                  10_000m
                                                : property.LivingAreaUnit.Value ==
                                                  (int)AreaUnit.Dunum
                                                    ? property.LivingAreaValue.Value *
                                                      1_000m
                                                    : (decimal?)null
                                ).HasValue &&
                                (!minimumSquareMeters.HasValue ||
                                 (
                                     property.LivingAreaUnit.Value ==
                                     (int)AreaUnit.SquareMeter
                                         ? property.LivingAreaValue.Value
                                         : property.LivingAreaUnit.Value ==
                                           (int)AreaUnit.SquareFoot
                                             ? property.LivingAreaValue.Value *
                                               0.09290304m
                                             : property.LivingAreaUnit.Value ==
                                               (int)AreaUnit.Hectare
                                                 ? property.LivingAreaValue.Value *
                                                   10_000m
                                                 : property.LivingAreaUnit.Value ==
                                                   (int)AreaUnit.Dunum
                                                     ? property.LivingAreaValue.Value *
                                                       1_000m
                                                     : (decimal?)null
                                 ) >= minimumSquareMeters) &&
                                (!maximumSquareMeters.HasValue ||
                                 (
                                     property.LivingAreaUnit.Value ==
                                     (int)AreaUnit.SquareMeter
                                         ? property.LivingAreaValue.Value
                                         : property.LivingAreaUnit.Value ==
                                           (int)AreaUnit.SquareFoot
                                             ? property.LivingAreaValue.Value *
                                               0.09290304m
                                             : property.LivingAreaUnit.Value ==
                                               (int)AreaUnit.Hectare
                                                 ? property.LivingAreaValue.Value *
                                                   10_000m
                                                 : property.LivingAreaUnit.Value ==
                                                   (int)AreaUnit.Dunum
                                                     ? property.LivingAreaValue.Value *
                                                       1_000m
                                                     : (decimal?)null
                                 ) <= maximumSquareMeters)));
        }
        if (criteria?.Property?.Rooms?.TotalRooms is { } totalRooms)
        {
            decimal? minimum = totalRooms.Minimum;
            decimal? maximum = totalRooms.Maximum;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.TotalRooms.HasValue &&
                                (!minimum.HasValue ||
                                 property.TotalRooms.Value >= minimum.Value) &&
                                (!maximum.HasValue ||
                                 property.TotalRooms.Value <= maximum.Value)));
        }
        if (criteria?.Property?.Rooms?.BedroomCount is { } bedroomCount)
        {
            int? minimum = bedroomCount.Minimum;
            int? maximum = bedroomCount.Maximum;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.BedroomCount.HasValue &&
                                (!minimum.HasValue ||
                                 property.BedroomCount.Value >= minimum.Value) &&
                                (!maximum.HasValue ||
                                 property.BedroomCount.Value <= maximum.Value)));
        }
        if (criteria?.Property?.Rooms?.BathroomCount is { } bathroomCount)
        {
            int? minimum = bathroomCount.Minimum;
            int? maximum = bathroomCount.Maximum;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.BathroomCount.HasValue &&
                                (!minimum.HasValue ||
                                 property.BathroomCount.Value >= minimum.Value) &&
                                (!maximum.HasValue ||
                                 property.BathroomCount.Value <= maximum.Value)));
        }
        if (criteria?.Property?.FurnishingQualities is { Count: > 0 } furnishingQualities)
        {
            int[] values =
                furnishingQualities
                    .Select(quality => (int)quality)
                    .Distinct()
                    .ToArray();

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.FurnishingQuality.HasValue &&
                                values.Contains(
                                    property.FurnishingQuality.Value)));
        }
        if (criteria?.Property?.RequiredFeatures is { Count: > 0 } requiredFeatures)
        {
            int[] requiredFeatureValues =
                requiredFeatures
                    .Select(feature => (int)feature)
                    .Distinct()
                    .ToArray();

            foreach (int requiredFeature in requiredFeatureValues)
            {
                int feature = requiredFeature;

                query =
                    query.Where(
                        listing =>
                            listing.SubjectType ==
                            MarketListingSubjectTypes.Property &&
                            _context.MarketProperties.Any(
                                property =>
                                    property.Id == listing.SubjectId &&
                                    property.Features.Contains(feature)));
            }
        }
        if (criteria?.Property?.ConstructionYear is { } constructionYear)
        {
            int? minimum = constructionYear.Minimum;
            int? maximum = constructionYear.Maximum;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.ConstructionYear.HasValue &&
                                (!minimum.HasValue ||
                                 property.ConstructionYear.Value >= minimum.Value) &&
                                (!maximum.HasValue ||
                                 property.ConstructionYear.Value <= maximum.Value)));
        }
        if (criteria?.Property?.ParkingSpaceCount is { } parkingSpaceCount)
        {
            int? minimum = parkingSpaceCount.Minimum;
            int? maximum = parkingSpaceCount.Maximum;

            query =
                query.Where(
                    listing =>
                        listing.SubjectType ==
                        MarketListingSubjectTypes.Property &&
                        _context.MarketProperties.Any(
                            property =>
                                property.Id == listing.SubjectId &&
                                property.ParkingSpaceCount.HasValue &&
                                (!minimum.HasValue ||
                                 property.ParkingSpaceCount.Value >= minimum.Value) &&
                                (!maximum.HasValue ||
                                 property.ParkingSpaceCount.Value <= maximum.Value)));
        }
        return query;
    }

    /// <summary>
    /// Properties in a district or city, however it is spelled (ADR-0126): those with all of its words,
    /// and those with the words written together. A name without letters has an empty key, which
    /// finds nothing.
    /// </summary>
    private IQueryable<Guid> PropertiesInPlace(string name)
    {
        string together = PlaceName.Key(name);
        string[] words = PlaceName.Words(name);
        IQueryable<Guid> writtenTogether = _context.MarketProperties
            .Where(property => property.PlaceWords.Contains(together))
            .Select(property => property.Id);

        if (words.Length < 2)
            return writtenTogether;

        IQueryable<MarketPropertyRecord> withAllWords = _context.MarketProperties;
        foreach (string word in words)
            withAllWords = withAllWords.Where(property => property.PlaceWords.Contains(word));

        // A union and not an "or", for which PostgreSQL would read every property.
        return withAllWords.Select(property => property.Id).Union(writtenTogether);
    }

    internal static string EscapeLikePattern(string value) =>
        value
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}
