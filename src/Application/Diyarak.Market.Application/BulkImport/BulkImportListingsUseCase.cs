using System.Globalization;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.BulkImport;

public sealed record BulkImportRow(
    string Category,
    string City,
    string? Governorate,
    string? District,
    string Headline,
    string PublishingRole,
    string TransactionIntent,
    decimal? Price,
    string? Currency,
    bool IsOnRequest,
    bool AllowCalls,
    bool AllowWhatsApp,
    int Number = 0,
    IReadOnlyList<BulkImportProblem>? Problems = null,
    BulkImportDetails? Details = null,
    string? Description = null,
    string? RentPeriod = null,
    bool IsNegotiable = false);

/// <summary>What is wrong in a row: its number in the spreadsheet, the column, and the text in it.</summary>
public sealed record BulkImportProblem(int Row, string Column, string? Value);

/// <param name="Created">Rows that became drafts.</param>
/// <param name="Failed">Rows with a mistake.</param>
/// <param name="Problems">The mistakes.</param>
/// <param name="Repeated">The numbers of the rows that the agency already has a listing for (ADR-0132).</param>
public sealed record BulkImportResult(int Created, int Failed, IReadOnlyList<BulkImportProblem> Problems, IReadOnlyList<int> Repeated);

public static class BulkImportErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.import.invalid_request", "The import data is invalid.");

    public static Error NotAnAgency { get; } =
        Error.Validation("market.import.not_an_agency", "Only agency owners can bulk-import listings.");

    public static Error TooManyRows { get; } =
        Error.Validation("market.import.too_many_rows", "The import exceeds the maximum of 200 rows.");

    public static Error FileRequired { get; } =
        Error.Validation("market.import.file_required", "A file is required.");

    public static Error FileTooLarge { get; } =
        Error.Validation("market.import.file_too_large", "File size must not exceed 2 MB.");

    public static Error UnreadableFile { get; } =
        Error.Validation("market.import.unreadable_file", "The file is neither an Excel workbook (.xlsx) nor a CSV file.");

    public static Error MissingColumns { get; } =
        Error.Validation("market.import.missing_columns", "The file lacks a required column: category, city, headline, publishingRole or transactionIntent.");

    public static Error UnclosedQuote { get; } =
        Error.Validation("market.import.unclosed_quote", "A quoted cell in the file never ends.");
}

public sealed class BulkImportListingsUseCase(
    IAgencyRepository agencies,
    IMarketPropertyRepository properties,
    IMarketListingRepository listings,
    IImportedListingQuery importedListings,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public const int MaximumRows = 200;

    // The limits of the portal's listing form.
    private const int MinimumHeadlineLength = 5;
    private const int MaximumHeadlineLength = 120;
    private const int MaximumPlaceLength = 100;
    private const decimal MaximumPrice = 10_000_000_000_000m;

    public async Task<Result<BulkImportResult>> ExecuteAsync(
        Guid actorUserId,
        IReadOnlyList<BulkImportRow> rows,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure<BulkImportResult>(BulkImportErrors.InvalidRequest);

        if (rows is null || rows.Count == 0)
            return Result.Failure<BulkImportResult>(BulkImportErrors.InvalidRequest);

        if (rows.Count > MaximumRows)
            return Result.Failure<BulkImportResult>(BulkImportErrors.TooManyRows);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure<BulkImportResult>(BulkImportErrors.NotAnAgency);

        int thisYear = timeProvider.GetUtcNow().Year;
        int failed = 0;
        List<(int Number, MarketProperty Property, MarketListing Listing)> ready = [];
        List<BulkImportProblem> problems = [];

        for (int i = 0; i < rows.Count; i++)
        {
            BulkImportRow row = rows[i].Number > 0 ? rows[i] : rows[i] with { Number = i + 1 };

            List<BulkImportProblem> found = ReadRow(row, actorUserId, thisYear, out MarketProperty? property, out MarketListing? listing);
            if (found.Count > 0)
            {
                problems.AddRange(found);
                failed++;
                continue;
            }

            ready.Add((row.Number, property!, listing!));
        }

        if (ready.Count == 0)
            return Result.Success(new BulkImportResult(0, failed, problems, []));

        // All or nothing: after a failure on the way, the same file can simply be uploaded again.
        Result<List<int>> repeated = await transactionRunner.ExecuteAsync(
            token => AddNewAsync(actorUserId, ready, token),
            cancellationToken);

        return repeated.IsSuccess
            ? Result.Success(new BulkImportResult(ready.Count - repeated.Value.Count, failed, problems, repeated.Value))
            : Result.Failure<BulkImportResult>(repeated.Error);
    }

    /// <summary>Saves the listings that the agency does not have yet, and returns the row numbers of the others.</summary>
    private async Task<Result<List<int>>> AddNewAsync(
        Guid actorUserId,
        List<(int Number, MarketProperty Property, MarketListing Listing)> ready,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportedListing> open = await importedListings.HoldAndListOpenAsync(
            actorUserId,
            [.. ready.Select(row => row.Listing.Headline!.Value).Distinct(StringComparer.Ordinal)],
            cancellationToken);
        Dictionary<ImportedListing, int> existing = open.CountBy(listing => listing).ToDictionary();
        List<int> repeated = [];

        foreach ((int number, MarketProperty property, MarketListing listing) in ready)
        {
            // Each listing stands for one row, so equal rows in one file, such as two alike flats in a
            // building, become as many listings.
            var key = ImportedListing.Of(listing, property);
            if (existing.GetValueOrDefault(key) is > 0 and int left)
            {
                existing[key] = left - 1;
                repeated.Add(number);
                continue;
            }

            await properties.AddAsync(property, cancellationToken);
            await listings.AddAsync(listing, cancellationToken);
        }

        return Result.Success(repeated);
    }

    /// <summary>Builds the property and its draft listing, or returns everything that is wrong in the row.</summary>
    private static List<BulkImportProblem> ReadRow(
        BulkImportRow row,
        Guid actorUserId,
        int thisYear,
        out MarketProperty? property,
        out MarketListing? listing)
    {
        property = null;
        listing = null;
        List<BulkImportProblem> problems = [.. row.Problems ?? []];

        PropertyCategory? category = ImportWords.Category(row.Category);
        PublishingRole? role = ImportWords.Role(row.PublishingRole);
        TransactionIntent? intent = ImportWords.Intent(row.TransactionIntent);
        SyrianGovernorate? governorate = ImportWords.Governorate(row.Governorate);

        Check(category is not null, "category", row.Category);
        Check(role is not null, "publishingRole", row.PublishingRole);
        Check(intent is not null, "transactionIntent", row.TransactionIntent);
        Check(governorate is not null || string.IsNullOrWhiteSpace(row.Governorate), "governorate", row.Governorate);
        Check(!string.IsNullOrWhiteSpace(row.City) && row.City.Length <= MaximumPlaceLength, "city", row.City);
        Check(row.District is null || row.District.Length <= MaximumPlaceLength, "district", row.District);
        Check(!string.IsNullOrWhiteSpace(row.Headline) && row.Headline.Length is >= MinimumHeadlineLength and <= MaximumHeadlineLength, "headline", row.Headline);

        Check(row.Description is null || ListingDescription.Tidy(row.Description).Length <= ListingDescription.MaximumLength, "description", null);

        Func<PropertyAddress, Guid, MarketProperty> createProperty =
            (row.Details ?? new BulkImportDetails()).Read(category, thisYear, (column, value) => Check(false, column, value));

        ListingPrice price = ListingPrice.OnRequest();
        if (!row.IsOnRequest)
        {
            bool sensible = row.Price is >= 1 and <= MaximumPrice && decimal.Round(row.Price.Value, 2) == row.Price.Value;
            if (!problems.Exists(problem => problem.Column == "price"))
                Check(sensible, "price", row.Price?.ToString(CultureInfo.InvariantCulture));

            string? currency = ImportWords.Currency(row.Currency);
            Check(currency is not null, "currency", row.Currency);
            // 300 for a month and 300 for a year are two offers, so a rent says which. A sale has none.
            RentPeriod? period = ImportWords.Period(row.RentPeriod);
            Check(period is not null || intent is null or TransactionIntent.Sell, "rentPeriod", row.RentPeriod);
            if (sensible && currency is not null)
                price = ListingPrice.Known(new Money(row.Price!.Value, Currency.Create(currency)), period, row.IsNegotiable);
        }

        if (problems.Count > 0)
            return problems;

        var address = new PropertyAddress(null, null, null, row.City, governorate: governorate, district: row.District);
        property = createProperty(address, actorUserId);

        var subjectReference = new ListingSubjectReference(property.Id, MarketListingSubjectTypes.Property);
        listing = new MarketListing(Guid.NewGuid(), actorUserId, subjectReference);
        listing.SetContext(new ListingContext(role!.Value, intent!.Value));
        listing.SetHeadline(new ListingHeadline(row.Headline));
        listing.SetDescription(string.IsNullOrWhiteSpace(row.Description) ? null : new ListingDescription(row.Description));
        listing.SetPrice(price);
        if (row.AllowCalls || row.AllowWhatsApp)
            listing.SetContact(new ListingContactOptions(row.AllowCalls, row.AllowWhatsApp));
        return problems;

        void Check(bool valid, string column, string? value)
        {
            if (!valid)
                problems.Add(new BulkImportProblem(row.Number, column, string.IsNullOrWhiteSpace(value) ? null : value));
        }
    }
}
