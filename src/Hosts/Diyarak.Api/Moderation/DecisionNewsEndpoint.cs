using System.Globalization;
using Diyarak.Api.Market;
using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>What the bell tells owners about decisions of moderators (ADR-0276).</summary>
internal static class DecisionNewsEndpoint
{
    private const string ReturnedHours = "featuredHoursReturned=";

    internal static void MapDecisionNewsEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/market/decisions/news", ListAsync).RequireMappedUserManagement().WithTags("Moderation").WithSummary("List the latest decisions of moderators about what the caller owns").WithName("ListDecisionNews");

    internal static async Task<IResult> ListAsync(IAuthenticatedActorAccessor actor, ListDecisionNewsUseCase useCase, HttpContext http, CancellationToken token)
    {
        http.Response.Headers.CacheControl = "no-store";
        IReadOnlyList<DecisionNewsItem> items = await useCase.ExecuteAsync(actor.GetRequiredUserId(), token);
        return Results.Ok(new DecisionNewsResponse([.. items.Select(item => new DecisionResponse(item.Id, item.Action, item.PageId, item.Name, item.At, HoursReturned(item.Details)))]));
    }

    private static int? HoursReturned(string? details) =>
        details is not null && details.StartsWith(ReturnedHours, StringComparison.Ordinal) &&
        int.TryParse(details.AsSpan(ReturnedHours.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int hours) ? hours : null;

    internal sealed record DecisionNewsResponse(IReadOnlyList<DecisionResponse> Items);

    internal sealed record DecisionResponse(Guid Id, ModerationLogAction Action, Guid PageId, string? Name, DateTimeOffset At, int? FeaturedHoursReturned);
}
