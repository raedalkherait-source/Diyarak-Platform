using Diyarak.Market.Application.BulkImport;

namespace Diyarak.Api.Market;

public static class MarketBulkImportEndpointRouteBuilderExtensions
{
    private const int MaximumFileBytes = 2 * 1024 * 1024;

    public static IEndpointRouteBuilder MapMarketBulkImportEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapPost("/api/market/import/csv", ImportCsvAsync)
            .RequireMappedUserManagement()
            .DisableAntiforgery()
            .WithRequestTimeout("Upload")
            .WithTags("Bulk Import").WithSummary("Import listings from an Excel workbook or a CSV file").WithName("ImportListingsCsv");

        return endpoints;
    }

    private static async Task<IResult> ImportCsvAsync(
        IFormFile file,
        IAuthenticatedActorAccessor actorAccessor,
        BulkImportListingsUseCase useCase,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();

        if (file is null || file.Length == 0)
            return ErrorResultMapper.ToProblemResult(BulkImportErrors.FileRequired, http);

        if (file.Length > MaximumFileBytes)
            return ErrorResultMapper.ToProblemResult(BulkImportErrors.FileTooLarge, http);

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);

        Result<IReadOnlyList<BulkImportRow>> rows = ImportFile.Read(buffer);
        if (!rows.IsSuccess)
            return ErrorResultMapper.ToProblemResult(rows.Error, http);

        Result<BulkImportResult> result = await useCase.ExecuteAsync(actorUserId, rows.Value, cancellationToken);

        return result.IsSuccess ? Results.Ok(result.Value) : ErrorResultMapper.ToProblemResult(result.Error, http);
    }
}
