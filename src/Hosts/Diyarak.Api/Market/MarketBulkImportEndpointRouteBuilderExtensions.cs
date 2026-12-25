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
            .WithTags("Bulk Import").WithSummary("Import listings from CSV").WithName("ImportListingsCsv");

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

        Result<string> text = ImportFileText.Read(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        if (!text.IsSuccess)
            return ErrorResultMapper.ToProblemResult(text.Error, http);

        Result<IReadOnlyList<BulkImportRow>> rows = CsvParser.Parse(text.Value);
        if (!rows.IsSuccess)
            return ErrorResultMapper.ToProblemResult(rows.Error, http);

        Result<BulkImportResult> result = await useCase.ExecuteAsync(actorUserId, rows.Value, cancellationToken);

        return result.IsSuccess ? Results.Ok(result.Value) : ErrorResultMapper.ToProblemResult(result.Error, http);
    }
}
