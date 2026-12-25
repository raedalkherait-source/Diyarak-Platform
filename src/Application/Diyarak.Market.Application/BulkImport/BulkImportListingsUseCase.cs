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
    IReadOnlyList<BulkImportProblem>? Problems = null);

/// <summary>What is wrong in a row: its number in the spreadsheet, the column, and the text in it.</summary>
public sealed record BulkImportProblem(int Row, string Column, string? Value);

public sealed record BulkImportResult(int Created, int Failed, IReadOnlyList<BulkImportProblem> Problems);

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
    IMarketListingRepository listings)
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

        int created = 0;
        int failed = 0;
        List<BulkImportProblem> problems = [];

        for (int i = 0; i < rows.Count; i++)
        {
            BulkImportRow row = rows[i].Number > 0 ? rows[i] : rows[i] with { Number = i + 1 };

            List<BulkImportProblem> found = ReadRow(row, actorUserId, out MarketProperty? property, out MarketListing? listing);
            if (found.Count > 0)
            {
                problems.AddRange(found);
                failed++;
                continue;
            }

            await properties.AddAsync(property!, cancellationToken);
            await listings.AddAsync(listing!, cancellationToken);
            created++;
        }

        return Result.Success(new BulkImportResult(created, failed, problems));
    }

    /// <summary>Builds the property and its draft listing, or returns everything that is wrong in the row.</summary>
    private static List<BulkImportProblem> ReadRow(
        BulkImportRow row,
        Guid actorUserId,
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

        ListingPrice price = ListingPrice.OnRequest();
        if (!row.IsOnRequest)
        {
            bool sensible = row.Price is >= 1 and <= MaximumPrice && decimal.Round(row.Price.Value, 2) == row.Price.Value;
            if (!problems.Exists(problem => problem.Column == "price"))
                Check(sensible, "price", row.Price?.ToString(CultureInfo.InvariantCulture));

            string? currency = ImportWords.Currency(row.Currency);
            Check(currency is not null, "currency", row.Currency);
            if (sensible && currency is not null)
                price = ListingPrice.Known(new Money(row.Price!.Value, Currency.Create(currency)));
        }

        if (problems.Count > 0)
            return problems;

        var address = new PropertyAddress(null, null, null, row.City, governorate: governorate, district: row.District);
        property = new MarketProperty(Guid.NewGuid(), category!.Value, address, ownerUserId: actorUserId);

        var subjectReference = new ListingSubjectReference(property.Id, MarketListingSubjectTypes.Property);
        listing = new MarketListing(Guid.NewGuid(), actorUserId, subjectReference);
        listing.SetContext(new ListingContext(role!.Value, intent!.Value));
        listing.SetHeadline(new ListingHeadline(row.Headline));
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
