using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Microsoft.AspNetCore.Mvc;
using Shared = Diyarak.Api.Market.MarketListingPhotoEndpointRouteBuilderExtensions;

namespace Diyarak.Api.Market;

/// <summary>Photos of contractors' work, with the same limits and answers as those of listings (ADR-0215).</summary>
internal static class MarketContractorPhotoEndpoints
{
    internal static void MapMarketContractorPhotoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapMethods("/api/market/public/contractors/{contractorId}/photos/{photoId}", [HttpMethods.Get, HttpMethods.Head], GetPublicContentAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy)
            .WithTags("Photos").WithSummary("Get public photo of a contractor's work").WithName("GetPublicContractorPhoto");

        endpoints
            .MapPost("/api/market/contractor/{contractorId}/photos", UploadAsync)
            .RequireMappedUserManagement()
            .WithMetadata(new RequestSizeLimitAttribute(ListingPhoto.MaximumSizeBytes + (64 * 1024)))
            .WithRequestTimeout("Upload")
            .WithTags("Photos").WithSummary("Upload a photo of a contractor's work").WithName("UploadContractorPhoto");
        endpoints.MapGet("/api/market/contractor/{contractorId}/photos", ListAsync).RequireMappedUserManagement().WithTags("Photos").WithSummary("List photos of a contractor's work").WithName("ListContractorPhotos");
        endpoints
            .MapGet("/api/market/contractor/{contractorId}/photos/{photoId}/content", GetOwnerContentAsync)
            .RequireMappedUserManagement()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy)
            .WithTags("Photos").WithSummary("Get photo content of a contractor's work (owner)").WithName("GetOwnerContractorPhotoContent");
        endpoints.MapDelete("/api/market/contractor/{contractorId}/photos/{photoId}", DeleteAsync).RequireMappedUserManagement().WithTags("Photos").WithSummary("Delete a photo of a contractor's work").WithName("DeleteContractorPhoto");
        endpoints.MapPut("/api/market/contractor/{contractorId}/photos/order", ReorderAsync).RequireMappedUserManagement().WithTags("Photos").WithSummary("Reorder photos of a contractor's work; the first is the cover").WithName("ReorderContractorPhotos");
    }

    private static string OwnerPhotoUrl(ListingPhoto photo) => $"/api/market/contractor/{photo.ListingId}/photos/{photo.Id}/content";

    internal static Shared.PublicListingPhotoResponse ToPublicResponse(ListingPhoto photo) =>
        new(photo.Id, $"/api/market/public/contractors/{photo.ListingId}/photos/{photo.Id}");

    private static async Task<IResult> UploadAsync(
        Guid contractorId,
        Guid? photoId,
        string? fingerprint,
        IAuthenticatedActorAccessor actor,
        UploadContractorPhotoUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<ListingPhoto> result = await useCase.ExecuteAsync(contractorId, actor.GetRequiredUserId(), httpContext.Request.Body, photoId, Shared.ParseFingerprint(fingerprint), cancellationToken);
        return result.IsSuccess
            ? Results.Created(OwnerPhotoUrl(result.Value), Shared.ToResponse(result.Value, OwnerPhotoUrl(result.Value)))
            : Shared.ToProblem(result.Error, httpContext);
    }

    private static async Task<IResult> ListAsync(Guid contractorId, IAuthenticatedActorAccessor actor, ListContractorPhotosUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ListingPhoto>> result = await useCase.ExecuteAsync(contractorId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new Shared.ListingPhotoCollectionResponse([.. result.Value.Select(photo => Shared.ToResponse(photo, OwnerPhotoUrl(photo)))]))
            : Shared.ToProblem(result.Error, httpContext);
    }

    private static async Task<IResult> GetOwnerContentAsync(Guid contractorId, Guid photoId, IAuthenticatedActorAccessor actor, GetContractorPhotoContentUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToPrivateContent(await useCase.ExecuteForOwnerAsync(contractorId, photoId, actor.GetRequiredUserId(), cancellationToken), httpContext);

    internal static async Task<IResult> GetModeratorContentAsync(Guid contractorId, Guid photoId, GetContractorPhotoContentUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToPrivateContent(await useCase.ExecuteForModeratorAsync(contractorId, photoId, cancellationToken), httpContext);

    private static async Task<IResult> GetPublicContentAsync(Guid contractorId, Guid photoId, GetContractorPhotoContentUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        await Shared.ToPublicContentAsync(await useCase.ExecutePublicAsync(contractorId, photoId, cancellationToken), httpContext);

    private static async Task<IResult> DeleteAsync(Guid contractorId, Guid photoId, IAuthenticatedActorAccessor actor, DeleteContractorPhotoUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToAnswer(await useCase.ExecuteAsync(contractorId, photoId, actor.GetRequiredUserId(), cancellationToken), httpContext);

    private static async Task<IResult> ReorderAsync(Guid contractorId, Shared.ReorderListingPhotosRequest? request, IAuthenticatedActorAccessor actor, ReorderContractorPhotosUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToAnswer(await useCase.ExecuteAsync(contractorId, actor.GetRequiredUserId(), request?.PhotoIds, cancellationToken), httpContext);

    private static IResult ToAnswer(Result result, HttpContext httpContext) =>
        result.IsSuccess ? Results.NoContent() : Shared.ToProblem(result.Error, httpContext);

    private static IResult ToPrivateContent(Result<ListingPhotoContent> result, HttpContext httpContext) =>
        result.IsSuccess
            ? Results.Stream(result.Value.Content, result.Value.Photo.Format.ToContentType())
            : Shared.ToProblem(result.Error, httpContext);
}
