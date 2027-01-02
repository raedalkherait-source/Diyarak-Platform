using Diyarak.Api.RateLimiting;

namespace Diyarak.Api.Market;

internal static class PublicListingContactEndpointRouteBuilderExtensions
{
    internal const string ContactPath = "/api/market/public/listings/{listingId}/contact";

    internal static IEndpointRouteBuilder MapPublicListingContactEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapGet(ContactPath, GetContactAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ContactPolicy)
            .WithTags("Public Listings").WithSummary("Get listing contact details").WithName("GetListingContact");

        return endpoints;
    }

    internal static async Task<IResult> GetContactAsync(
        string listingId,
        GetListingContactUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        KeepPrivate(httpContext);

        if (!Guid.TryParse(listingId, out Guid parsedListingId))
            return ErrorResultMapper.ToProblemResult(GetListingContactErrors.NotFound, httpContext);

        Result<ListingContactDetails> result =
            await useCase.ExecuteAsync(parsedListingId, await httpContext.FindVisitorUserIdAsync(), cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        ListingContactDetails contact = result.Value;
        return Results.Ok(ToResponse(contact.PhoneNumber, contact.AllowCalls, contact.AllowWhatsApp));
    }

    /// <summary>Phone numbers must not be cached by shared caches or indexed by search engines.</summary>
    internal static void KeepPrivate(HttpContext httpContext)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        httpContext.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }

    internal static PublicListingContactResponse ToResponse(PhoneNumber phone, bool allowCalls, bool allowWhatsApp) =>
        new(
            phone.Value,
            allowCalls ? $"tel:{phone.Value}" : null,
            allowWhatsApp ? $"https://wa.me/{phone.Value.TrimStart('+')}" : null);

    internal sealed record PublicListingContactResponse(
        string PhoneNumber,
        string? CallUrl,
        string? WhatsAppUrl);
}
