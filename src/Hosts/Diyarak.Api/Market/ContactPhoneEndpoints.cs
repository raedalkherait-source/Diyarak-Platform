namespace Diyarak.Api.Market;

/// <summary>The number that the signed-in user shows to visitors. Nobody checks whose it is (ADR-0290).</summary>
internal static class ContactPhoneEndpoints
{
    internal const string Path = "/api/market/contact-phone";

    internal static IEndpointRouteBuilder MapContactPhoneEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, GetAsync).RequireMappedUserManagement().WithTags("Contact").WithSummary("Get the number visitors contact me at").WithName("GetContactPhone");
        endpoints.MapPut(Path, SetAsync).RequireMappedUserManagement().WithTags("Contact").WithSummary("Set the number visitors contact me at").WithName("SetContactPhone");
        return endpoints;
    }

    internal static async Task<IResult> GetAsync(
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        IContactPhoneLookup phones,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        PhoneNumber? phone = await phones.FindContactPhoneAsync(actorAccessor.GetRequiredUserId(), cancellationToken);
        return Results.Ok(new ContactPhone(phone?.Value));
    }

    internal static async Task<IResult> SetAsync(
        ContactPhone request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        SetContactPhoneUseCase useCase,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), request.PhoneNumber, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal sealed record ContactPhone(string? PhoneNumber);
}
