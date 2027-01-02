using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Microsoft.AspNetCore.Mvc;
using Shared = Diyarak.Api.Market.MarketListingPhotoEndpointRouteBuilderExtensions;

namespace Diyarak.Api.Market;

/// <summary>Photos of off-plan projects, with the same limits and answers as those of listings (ADR-0209).</summary>
internal static class MarketProjectPhotoEndpoints
{
    internal static void MapMarketProjectPhotoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapMethods("/api/market/public/offplan/{projectId}/photos/{photoId}", [HttpMethods.Get, HttpMethods.Head], GetPublicContentAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy)
            .WithTags("Photos").WithSummary("Get public photo of an off-plan project").WithName("GetPublicProjectPhoto");

        endpoints
            .MapPost("/api/market/offplan/{projectId}/photos", UploadAsync)
            .RequireMappedUserManagement()
            .WithMetadata(new RequestSizeLimitAttribute(ListingPhoto.MaximumSizeBytes + (64 * 1024)))
            .WithRequestTimeout("Upload")
            .WithTags("Photos").WithSummary("Upload a photo of an off-plan project").WithName("UploadProjectPhoto");
        endpoints.MapGet("/api/market/offplan/{projectId}/photos", ListAsync).RequireMappedUserManagement().WithTags("Photos").WithSummary("List photos of an off-plan project").WithName("ListProjectPhotos");
        endpoints
            .MapGet("/api/market/offplan/{projectId}/photos/{photoId}/content", GetOwnerContentAsync)
            .RequireMappedUserManagement()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy)
            .WithTags("Photos").WithSummary("Get photo content of an off-plan project (owner)").WithName("GetOwnerProjectPhotoContent");
        endpoints.MapDelete("/api/market/offplan/{projectId}/photos/{photoId}", DeleteAsync).RequireMappedUserManagement().WithTags("Photos").WithSummary("Delete a photo of an off-plan project").WithName("DeleteProjectPhoto");
        endpoints.MapPut("/api/market/offplan/{projectId}/photos/order", ReorderAsync).RequireMappedUserManagement().WithTags("Photos").WithSummary("Reorder photos of an off-plan project; the first is the cover").WithName("ReorderProjectPhotos");
    }

    private static string OwnerPhotoUrl(ListingPhoto photo) => $"/api/market/offplan/{photo.ListingId}/photos/{photo.Id}/content";

    internal static Shared.PublicListingPhotoResponse ToPublicResponse(ListingPhoto photo) =>
        new(photo.Id, $"/api/market/public/offplan/{photo.ListingId}/photos/{photo.Id}");

    private static async Task<IResult> UploadAsync(
        Guid projectId,
        Guid? photoId,
        string? fingerprint,
        IAuthenticatedActorAccessor actor,
        UploadProjectPhotoUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<ListingPhoto> result = await useCase.ExecuteAsync(projectId, actor.GetRequiredUserId(), httpContext.Request.Body, photoId, Shared.ParseFingerprint(fingerprint), cancellationToken);
        return result.IsSuccess
            ? Results.Created(OwnerPhotoUrl(result.Value), Shared.ToResponse(result.Value, OwnerPhotoUrl(result.Value)))
            : Shared.ToProblem(result.Error, httpContext);
    }

    private static async Task<IResult> ListAsync(Guid projectId, IAuthenticatedActorAccessor actor, ListProjectPhotosUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ListingPhoto>> result = await useCase.ExecuteAsync(projectId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new Shared.ListingPhotoCollectionResponse([.. result.Value.Select(photo => Shared.ToResponse(photo, OwnerPhotoUrl(photo)))]))
            : Shared.ToProblem(result.Error, httpContext);
    }

    private static async Task<IResult> GetOwnerContentAsync(Guid projectId, Guid photoId, IAuthenticatedActorAccessor actor, GetProjectPhotoContentUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToPrivateContent(await useCase.ExecuteForOwnerAsync(projectId, photoId, actor.GetRequiredUserId(), cancellationToken), httpContext);

    internal static async Task<IResult> GetModeratorContentAsync(Guid projectId, Guid photoId, GetProjectPhotoContentUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToPrivateContent(await useCase.ExecuteForModeratorAsync(projectId, photoId, cancellationToken), httpContext);

    private static async Task<IResult> GetPublicContentAsync(Guid projectId, Guid photoId, GetProjectPhotoContentUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        await Shared.ToPublicContentAsync(await useCase.ExecutePublicAsync(projectId, photoId, cancellationToken), httpContext);

    private static async Task<IResult> DeleteAsync(Guid projectId, Guid photoId, IAuthenticatedActorAccessor actor, DeleteProjectPhotoUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToAnswer(await useCase.ExecuteAsync(projectId, photoId, actor.GetRequiredUserId(), cancellationToken), httpContext);

    private static async Task<IResult> ReorderAsync(Guid projectId, Shared.ReorderListingPhotosRequest? request, IAuthenticatedActorAccessor actor, ReorderProjectPhotosUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
        ToAnswer(await useCase.ExecuteAsync(projectId, actor.GetRequiredUserId(), request?.PhotoIds, cancellationToken), httpContext);

    private static IResult ToAnswer(Result result, HttpContext httpContext) =>
        result.IsSuccess ? Results.NoContent() : Shared.ToProblem(result.Error, httpContext);

    private static IResult ToPrivateContent(Result<ListingPhotoContent> result, HttpContext httpContext) =>
        result.IsSuccess
            ? Results.Stream(result.Value.Content, result.Value.Photo.Format.ToContentType())
            : Shared.ToProblem(result.Error, httpContext);
}
