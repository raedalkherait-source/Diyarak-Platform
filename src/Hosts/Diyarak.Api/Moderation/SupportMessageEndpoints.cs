using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.SupportMessages;

namespace Diyarak.Api.Moderation;

/// <summary>Messages from the contact page, and what moderators do with them (ADR-0206).</summary>
internal static class SupportMessageEndpoints
{
    internal static void MapSupportMessageEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapPost("/api/market/public/messages", SendAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.MessagePolicy)
            .WithTags("Moderation").WithSummary("Write to Diyarak").WithName("SendSupportMessage");

    internal static void MapSupportMessageEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/messages", ListAsync).WithTags("Moderation").WithSummary("List open messages, longest waiting first").WithName("ListSupportMessages");
        group.MapPost("/messages/{messageId}/close", CloseAsync).WithTags("Moderation").WithSummary("Close a message, which deletes it").WithName("CloseSupportMessage");
    }

    private static async Task<IResult> SendAsync(MessageRequest? request, SendSupportMessageUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (request is null || !Enum.TryParse(request.Topic, ignoreCase: false, out SupportTopic topic))
            return ErrorResultMapper.ToProblemResult(SupportMessageErrors.InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(topic, request.Name, request.Contact, request.Text, cancellationToken);
        return result.IsSuccess
            ? Results.Accepted()
            : ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == SupportMessageErrors.TooManyMessages ? StatusCodes.Status429TooManyRequests : null);
    }

    private static async Task<IResult> ListAsync(ListSupportMessagesUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken, int page = 1)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        Result<SupportMessagePage> result = await useCase.ExecuteAsync(page, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new MessagesResponse(
                [.. result.Value.Items.Select(message => new MessageResponse(message.Id, message.Topic.ToString(), message.Name, message.Contact, message.Text, message.CreatedAt))],
                page,
                result.Value.HasMore))
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static async Task<IResult> CloseAsync(Guid messageId, IAuthenticatedActorAccessor actor, CloseSupportMessageUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(messageId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal sealed record MessageRequest(string? Topic, string? Name, string? Contact, string? Text);

    private sealed record MessageResponse(Guid MessageId, string Topic, string Name, string Contact, string Text, DateTimeOffset CreatedAt);

    private sealed record MessagesResponse(IReadOnlyList<MessageResponse> Items, int Page, bool HasMore);
}
