using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.Tests;

public sealed class BulkImportTests
{
    [Fact]
    public void CsvParser_parses_valid_csv()
    {
        const string csv = """
            category,city,governorate,headline,publishingRole,transactionIntent,price,currency,isOnRequest,allowCalls,allowWhatsApp
            Apartment,دمشق,Damascus,شقة للبيع,Owner,Sell,50000000,SYP,false,true,true
            Plot,حلب,Aleppo,أرض للبيع,Owner,Sell,,,,true,false
            """;

        Result<IReadOnlyList<BulkImportRow>> result = CsvParser.Parse(csv);
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Apartment", result.Value[0].Category);
        Assert.Equal("دمشق", result.Value[0].City);
        Assert.Equal("Damascus", result.Value[0].Governorate);
        Assert.Equal(50000000m, result.Value[0].Price);
        Assert.False(result.Value[0].IsOnRequest);
        Assert.True(result.Value[1].AllowCalls);
        Assert.False(result.Value[1].AllowWhatsApp);
    }

    [Fact]
    public void CsvParser_rejects_empty_input()
    {
        Assert.False(CsvParser.Parse("").IsSuccess);
        Assert.False(CsvParser.Parse("  ").IsSuccess);
    }

    [Fact]
    public void CsvParser_rejects_missing_required_headers()
    {
        const string csv = "category,city\nApartment,دمشق";
        Assert.False(CsvParser.Parse(csv).IsSuccess);
    }

    [Fact]
    public void CsvParser_parses_isOnRequest_rows()
    {
        const string csv = """
            category,city,headline,publishingRole,transactionIntent,isOnRequest,allowCalls,allowWhatsApp
            House,حمص,بيت للبيع,Owner,Sell,true,true,true
            """;

        Result<IReadOnlyList<BulkImportRow>> result = CsvParser.Parse(csv);
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.True(result.Value[0].IsOnRequest);
        Assert.Null(result.Value[0].Price);
    }

    [Fact]
    public async Task Execute_rejects_empty_actor()
    {
        var useCase = CreateUseCase(withAgency: false);
        Result<BulkImportResult> result = await useCase.ExecuteAsync(Guid.Empty, [MakeRow()]);
        Assert.Equal(BulkImportErrors.InvalidRequest, result.Error);
    }

    [Fact]
    public async Task Execute_rejects_empty_rows()
    {
        var useCase = CreateUseCase(withAgency: false);
        Result<BulkImportResult> result = await useCase.ExecuteAsync(Guid.NewGuid(), []);
        Assert.Equal(BulkImportErrors.InvalidRequest, result.Error);
    }

    [Fact]
    public async Task Execute_rejects_too_many_rows()
    {
        var useCase = CreateUseCase(withAgency: false);
        var rows = Enumerable.Range(0, 201).Select(_ => MakeRow()).ToList();
        Result<BulkImportResult> result = await useCase.ExecuteAsync(Guid.NewGuid(), rows);
        Assert.Equal(BulkImportErrors.TooManyRows, result.Error);
    }

    [Fact]
    public async Task Execute_rejects_non_agency_user()
    {
        var useCase = CreateUseCase(withAgency: false);
        Result<BulkImportResult> result = await useCase.ExecuteAsync(Guid.NewGuid(), [MakeRow()]);
        Assert.Equal(BulkImportErrors.NotAnAgency, result.Error);
    }

    [Fact]
    public async Task Execute_creates_property_and_draft_listing()
    {
        (BulkImportListingsUseCase useCase, Guid userId, InMemoryPropertyRepo props, InMemoryListingRepo listings) = CreateUseCaseWithAgency();

        Result<BulkImportResult> result = await useCase.ExecuteAsync(userId, [MakeRow()]);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Created);
        Assert.Equal(0, result.Value.Failed);
        Assert.Single(props.All);
        Assert.Single(listings.All);
        Assert.Equal(ListingStatus.Draft, listings.All[0].Status);
    }

    [Fact]
    public async Task Execute_reports_invalid_rows_without_stopping()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();

        var rows = new List<BulkImportRow>
        {
            MakeRow(),
            MakeRow(category: "InvalidCategory"),
            MakeRow(publishingRole: "BadRole"),
            MakeRow(),
        };

        Result<BulkImportResult> result = await useCase.ExecuteAsync(userId, rows);
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Created);
        Assert.Equal(2, result.Value.Failed);
        Assert.Equal([new BulkImportProblem(2, "category", "InvalidCategory"), new BulkImportProblem(3, "publishingRole", "BadRole")], result.Value.Problems);
    }

    [Fact]
    public async Task Execute_validates_governorate()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();
        Result<BulkImportResult> result = await useCase.ExecuteAsync(userId, [MakeRow(governorate: "FakeGov")]);
        Assert.Equal(1, result.Value.Failed);
        Assert.Equal("governorate", Assert.Single(result.Value.Problems).Column);
    }

    [Fact]
    public async Task Execute_validates_price()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();
        var row = new BulkImportRow("Apartment", "دمشق", null, null, "شقة للبيع", "Owner", "Sell", null, null, false, true, true);
        Result<BulkImportResult> result = await useCase.ExecuteAsync(userId, [row]);
        Assert.Equal(1, result.Value.Failed);
        Assert.Equal(["price", "currency"], result.Value.Problems.Select(problem => problem.Column));
    }

    [Fact]
    public async Task Execute_with_on_request_price()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, InMemoryListingRepo listings) = CreateUseCaseWithAgency();
        var row = new BulkImportRow("Apartment", "دمشق", "Damascus", null, "شقة بسعر على الطلب", "Owner", "Sell", null, null, true, true, true);
        Result<BulkImportResult> result = await useCase.ExecuteAsync(userId, [row]);
        Assert.Equal(1, result.Value.Created);
        Assert.True(listings.All[0].Price!.IsOnRequest);
    }

    [Theory]
    [InlineData("شقة", "طرطوس", "شقة للبيع", "مكتب عقاري", "للبيع", "5000", "دولار", null)]
    [InlineData("ارض", "اللاذقيه", "شقة للبيع", "المالك", "بيع", "5000", "ل.س جديدة", null)]
    [InlineData("House", null, "بيت للبيع", "Owner", "Sell", "5000", "ليرة سورية جديدة", null)]
    [InlineData("House", null, "بيت للبيع", "Owner", "Sell", "5000", "ليرة سورية", "currency")]
    [InlineData("House", null, "بيت للبيع", "Owner", "Sell", "5000", "ل.س", "currency")]
    [InlineData("apartment", "damascus", "شقة للبيع", "owner", "sell", "0.5", "usd", "price")]
    [InlineData("1", null, "شقة للبيع", "Owner", "Sell", "5000", "$", "category")]
    [InlineData("House", null, "بيت", "Owner", "Sell", "5000", "USD", "headline")]
    [InlineData("House", null, "بيت للبيع", "Owner", "Sell", "10000000000001", "USD", "price")]
    [InlineData("House", null, "بيت للبيع", "Owner", "Sell", "5000.123", "USD", "price")]
    [InlineData("House", null, "بيت للبيع", "Owner", "Sell", "5000", "ABC", "currency")]
    public async Task Rows_follow_the_rules_of_the_listing_form(
        string category, string? governorate, string headline, string role, string intent, string price, string currency, string? wrongColumn)
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();
        decimal amount = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        BulkImportResult result = (await useCase.ExecuteAsync(userId, [MakeRow(category, governorate: governorate, headline: headline, publishingRole: role, transactionIntent: intent, price: amount, currency: currency)])).Value;

        Assert.Equal(wrongColumn is null ? [] : [wrongColumn], result.Problems.Select(problem => problem.Column));
        Assert.Equal(wrongColumn is null ? 1 : 0, result.Created);
    }

    [Fact]
    public async Task A_row_describes_the_property()
    {
        (BulkImportListingsUseCase useCase, Guid userId, InMemoryPropertyRepo properties, _) = CreateUseCaseWithAgency();
        const string csv = """
            نوع العقار;المدينة;عنوان الإعلان;صفة المعلن;نوع العرض;السعر عند الطلب;المساحة (م²);عدد الغرف;غرف النوم;الحمامات;الطابق;عدد طوابق البناء;الإكساء;الوضع القانوني;نوع العقار التجاري;سنة البناء;عدد مواقف السيارات;المزايا
            عقار تجاري;حلب;مكتب للبيع;المالك;للبيع;نعم;١٢٠٫٥;4;3;1;قبو;6;سوبر ديلوكس;طابو أخضر;مكتب / عيادة;٢٠١٥;2;"المصعد، شرفة / تراس; طاقه شمسية, مصعد،"
            شقة;حلب;شقة للبيع;المالك;للبيع;نعم;;;;;;;;;;;;
            """;

        BulkImportResult result = (await useCase.ExecuteAsync(userId, CsvParser.Parse(csv).Value)).Value;

        Assert.Empty(result.Problems);
        MarketProperty office = properties.All[0];
        Assert.Equal(new Area(120.5m, AreaUnit.SquareMeter), office.LivingArea);
        Assert.Equal((4m, 3, 1), (office.TotalRooms, office.BedroomCount, office.BathroomCount));
        Assert.Equal((-1, 6), (office.FloorNumber, office.BuildingFloorCount));
        Assert.Equal((FinishingLevel.SuperDeluxe, LegalTitleType.GreenTitleDeed), (office.FinishingLevel, office.LegalTitleType));
        Assert.Equal(CommercialPropertySubtype.OfficeOrPractice, office.CommercialSubtype);
        Assert.Equal((2015, 2), (office.ConstructionYear, office.ParkingSpaceCount));
        Assert.Equal([PropertyFeature.Elevator, PropertyFeature.BalconyOrTerrace, PropertyFeature.SolarPowerSystem], office.Features);
        Assert.Null(properties.All[1].ConstructionYear);
        Assert.Empty(properties.All[1].Features);
        Assert.Null(properties.All[1].LivingArea);
        Assert.Null(properties.All[1].FloorNumber);
    }

    [Theory]
    [InlineData("2.5 دونم", "2.5")]
    [InlineData("٢٥٠دونم ", "250")]
    [InlineData("0 دونم", null)]
    [InlineData("10001 دونم", null)]
    [InlineData("دونم", null)]
    [InlineData("100001", null)]
    public async Task Land_can_be_measured_in_dunums(string typed, string? dunums)
    {
        (BulkImportListingsUseCase useCase, Guid userId, InMemoryPropertyRepo properties, _) = CreateUseCaseWithAgency();
        string csv = $"""
            نوع العقار;المدينة;عنوان الإعلان;صفة المعلن;نوع العرض;السعر عند الطلب;المساحة (م²)
            أرض;حلب;أرض للبيع;المالك;للبيع;نعم;{typed}
            """;

        BulkImportResult result = (await useCase.ExecuteAsync(userId, CsvParser.Parse(csv).Value)).Value;

        if (dunums is null)
        {
            Assert.Equal("livingArea", Assert.Single(result.Problems).Column);
            return;
        }

        Assert.Empty(result.Problems);
        Assert.Equal(new Area(decimal.Parse(dunums, System.Globalization.CultureInfo.InvariantCulture), AreaUnit.Dunum), Assert.Single(properties.All).LivingArea);
    }

    [Fact]
    public async Task Every_wrong_fact_about_the_property_is_named()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();
        BulkImportRow[] rows =
        [
            MakeRow() with { Details = new("0.5", "3.5", "101", "كثير", "201", "0", "فاخر", "ملك", "قلعة", "15", "1001", "مصعد، مسبح، مهبط") },
            MakeRow() with { Details = new("100001", FloorNumber: "4", BuildingFloorCount: "3", CommercialSubtype: "محل") },
            MakeRow() with { Details = new("85.5555", "-1", FloorNumber: "-6") },
        ];

        BulkImportResult result = (await useCase.ExecuteAsync(userId, rows)).Value;

        Assert.Equal(3, result.Failed);
        Assert.Equal(
            ["livingArea", "totalRooms", "bedroomCount", "bathroomCount", "floorNumber", "buildingFloorCount", "finishingLevel", "legalTitleType", "commercialSubtype", "constructionYear", "parkingSpaceCount", "features", "features"],
            result.Problems.Where(problem => problem.Row == 1).Select(problem => problem.Column));
        Assert.Equal(["مسبح", "مهبط"], result.Problems.Where(problem => problem.Column == "features").Select(problem => problem.Value));
        Assert.Equal(["livingArea", "floorNumber", "commercialSubtype"], result.Problems.Where(problem => problem.Row == 2).Select(problem => problem.Column));
        Assert.Equal(["livingArea", "totalRooms", "floorNumber"], result.Problems.Where(problem => problem.Row == 3).Select(problem => problem.Column));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("أرضي", 0)]
    [InlineData("الطابق الارضي", 0)]
    [InlineData("قبو", -1)]
    [InlineData("-2", -2)]
    [InlineData("\u200E\u2212\u0662", -2)]
    [InlineData("200", 200)]
    public async Task Floors_are_numbers_or_words(string text, int floor)
    {
        (BulkImportListingsUseCase useCase, Guid userId, InMemoryPropertyRepo properties, _) = CreateUseCaseWithAgency();

        await useCase.ExecuteAsync(userId, [MakeRow() with { Details = new(FloorNumber: text) }]);

        Assert.Equal(floor, Assert.Single(properties.All).FloorNumber);
    }

    [Theory]
    [InlineData("للإيجار", "سنوياً", RentPeriod.Year, null)]
    [InlineData("إيجار مؤقت", "يوم", RentPeriod.Day, null)]
    [InlineData("للإيجار", null, null, "rentPeriod")]
    [InlineData("للإيجار", "أسبوع", null, "rentPeriod")]
    [InlineData("للبيع", null, null, null)]
    [InlineData("للبيع", "شهر", null, null)]
    public async Task A_rent_says_what_it_is_paid_for(string intent, string? period, RentPeriod? expected, string? wrongColumn)
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, InMemoryListingRepo listings) = CreateUseCaseWithAgency();

        BulkImportResult result = (await useCase.ExecuteAsync(userId, [MakeRow(transactionIntent: intent) with { RentPeriod = period }])).Value;

        Assert.Equal(wrongColumn, result.Problems.SingleOrDefault()?.Column);
        Assert.Equal(expected, listings.All.SingleOrDefault()?.Price!.RentPeriod);
    }

    [Fact]
    public async Task A_price_can_be_negotiable_but_not_one_on_request()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, InMemoryListingRepo listings) = CreateUseCaseWithAgency();

        await useCase.ExecuteAsync(userId, [MakeRow() with { IsNegotiable = true }, MakeRow() with { Headline = "بيت بلا سعر", IsNegotiable = true, IsOnRequest = true }]);

        Assert.Equal([true, false], listings.All.OrderBy(listing => listing.Price!.IsOnRequest).Select(listing => listing.Price!.IsNegotiable));
    }

    [Fact]
    public async Task A_row_without_contact_becomes_a_draft_without_contact()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, InMemoryListingRepo listings) = CreateUseCaseWithAgency();

        await useCase.ExecuteAsync(userId, [MakeRow() with { AllowCalls = false, AllowWhatsApp = false }]);

        Assert.Null(Assert.Single(listings.All).Contact);
    }

    [Fact]
    public async Task Long_names_are_refused()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();
        string tooLong = new('ش', 121);
        BulkImportRow row = MakeRow(city: tooLong, headline: tooLong) with { District = tooLong, Number = 9 };

        BulkImportResult result = (await useCase.ExecuteAsync(userId, [row])).Value;

        Assert.Equal(1, result.Failed);
        Assert.Equal(["city", "district", "headline"], result.Problems.Select(problem => problem.Column));
        Assert.All(result.Problems, problem => Assert.Equal(9, problem.Row));
    }

    [Fact]
    public async Task Uploading_a_file_again_adds_only_what_is_new()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, InMemoryListingRepo listings) = CreateUseCaseWithAgency();
        BulkImportRow wrong = MakeRow(headline: "شقة بلا سعر", price: null);

        BulkImportResult first = (await useCase.ExecuteAsync(userId, [MakeRow(), wrong])).Value;
        Assert.Equal((1, 1), (first.Created, first.Failed));
        Assert.Empty(first.Repeated);

        BulkImportResult second = (await useCase.ExecuteAsync(userId, [MakeRow(), wrong with { Price = 100 }])).Value;
        Assert.Equal((1, 0), (second.Created, second.Failed));
        Assert.Equal([1], second.Repeated);
        Assert.Equal(2, listings.All.Count);
    }

    [Fact]
    public async Task Equal_rows_in_one_file_are_as_many_listings()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, InMemoryListingRepo listings) = CreateUseCaseWithAgency();

        Assert.Equal(2, (await useCase.ExecuteAsync(userId, [MakeRow(), MakeRow()])).Value.Created);

        BulkImportResult again = (await useCase.ExecuteAsync(userId, [MakeRow(), MakeRow(), MakeRow()])).Value;
        Assert.Equal(1, again.Created);
        Assert.Equal([1, 2], again.Repeated);
        Assert.Equal(3, listings.All.Count);
    }

    [Fact]
    public async Task A_row_that_differs_in_any_column_is_another_listing()
    {
        (BulkImportListingsUseCase useCase, Guid userId, _, _) = CreateUseCaseWithAgency();
        BulkImportRow row = MakeRow();
        await useCase.ExecuteAsync(userId, [row]);

        BulkImportRow[] others =
        [
            row with { Headline = "شقة أخرى للبيع" },
            row with { Price = 1 },
            row with { Currency = "USD" },
            row with { IsOnRequest = true },
            row with { Category = "House" },
            row with { City = "حلب" },
            row with { Governorate = "Aleppo" },
            row with { District = "المزة" },
            row with { PublishingRole = "ProfessionalOrAgent" },
            row with { TransactionIntent = "Rent", RentPeriod = "Month" },
            row with { TransactionIntent = "Rent", RentPeriod = "Year" },
        ];
        BulkImportResult result = (await useCase.ExecuteAsync(userId, others)).Value;

        Assert.Empty(result.Problems);
        Assert.Equal(others.Length, result.Created);
    }

    private sealed class DirectRunner : IMarketTransactionRunner
    {
        public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);
    }

    /// <summary>What the import saved, as the database would list it.</summary>
    private sealed class StoredListings(List<MarketProperty> properties, List<MarketListing> listings) : IImportedListingQuery
    {
        public Task<IReadOnlyList<ImportedListing>> HoldAndListOpenAsync(Guid publisherUserId, IReadOnlyCollection<string> headlines, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImportedListing>>(
            [
                .. listings
                    .Where(listing => listing.PublisherUserId == publisherUserId && headlines.Contains(listing.Headline!.Value))
                    .Select(listing => ImportedListing.Of(listing, properties.Single(property => property.Id == listing.SubjectReference.SubjectId))),
            ]);
    }

    private static BulkImportRow MakeRow(
        string category = "Apartment",
        string city = "دمشق",
        string? governorate = "Damascus",
        string headline = "شقة للبيع في دمشق",
        string publishingRole = "Owner",
        string transactionIntent = "Sell",
        decimal? price = 50000000,
        string? currency = "SYP",
        bool isOnRequest = false) =>
        new(category, city, governorate, null, headline, publishingRole, transactionIntent, price, currency, isOnRequest, true, true);

    private static BulkImportListingsUseCase CreateUseCase(bool withAgency)
    {
        var agencies = new InMemoryAgencyRepo();
        return new BulkImportListingsUseCase(agencies, new InMemoryPropertyRepo(), new InMemoryListingRepo(), new StoredListings([], []), new DirectRunner(), TimeProvider.System);
    }

    private static (BulkImportListingsUseCase, Guid, InMemoryPropertyRepo, InMemoryListingRepo) CreateUseCaseWithAgency()
    {
        Guid userId = Guid.NewGuid();
        Agency agency = Agency.Create(Guid.NewGuid(), userId, "Test Agency", null, null, "دمشق");
        var agencies = new InMemoryAgencyRepo();
        agencies.Add(agency);
        var props = new InMemoryPropertyRepo();
        var listings = new InMemoryListingRepo();
        return (new BulkImportListingsUseCase(agencies, props, listings, new StoredListings(props.All, listings.All), new DirectRunner(), TimeProvider.System), userId, props, listings);
    }

    private sealed class InMemoryAgencyRepo : IAgencyRepository
    {
        private readonly List<Agency> _agencies = [];
        public void Add(Agency a) => _agencies.Add(a);
        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken ct = default) =>
            Task.FromResult(_agencies.Find(a => a.Id == agencyId));
        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult(_agencies.Find(a => a.OwnerUserId == ownerUserId));
        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(_agencies.Where(a => ids.Contains(a.OwnerUserId)).ToDictionary(a => a.OwnerUserId));
        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(_agencies.Where(a => agencyIds.Contains(a.Id)).ToDictionary(a => a.Id));
        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([.. _agencies.Where(a => a.VerificationStatus == status).Take(take)]);
        public Task<bool> TryAddAsync(Agency agency, CancellationToken ct = default)
        {
            if (_agencies.Exists(a => a.OwnerUserId == agency.OwnerUserId)) return Task.FromResult(false);
            _agencies.Add(agency);
            return Task.FromResult(true);
        }
        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken ct = default) =>
            Task.FromResult(true);
    }

    internal sealed class InMemoryPropertyRepo : IMarketPropertyRepository
    {
        public List<MarketProperty> All { get; } = [];
        public Task<MarketProperty?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(All.Find(p => p.Id == id));
        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>([.. All.Where(p => p.OwnerUserId == ownerUserId)]);
        public Task AddAsync(MarketProperty property, CancellationToken ct = default)
        {
            All.Add(property);
            return Task.CompletedTask;
        }
        public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken ct = default) =>
            Task.FromResult(true);
    }

    internal sealed class InMemoryListingRepo : IMarketListingRepository
    {
        public List<MarketListing> All { get; } = [];
        public Task<MarketListing?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(All.Find(l => l.Id == id));
        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. All.Where(l => l.PublisherUserId == publisherUserId)]);
        public Task AddAsync(MarketListing listing, CancellationToken ct = default)
        {
            All.Add(listing);
            return Task.CompletedTask;
        }
        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken ct = default) =>
            Task.FromResult(true);
    }
}
