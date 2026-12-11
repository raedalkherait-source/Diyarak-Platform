namespace Diyarak.Api.Authentication;

internal static class AuthenticatedActorAccessorExtensions
{
    internal static Guid GetRequiredUserId(this IAuthenticatedActorAccessor actorAccessor)
    {
        ArgumentNullException.ThrowIfNull(actorAccessor);

        return actorAccessor.UserId is { } userId && userId != Guid.Empty
            ? userId
            : throw new InvalidOperationException(
                "The mapped-user authorization policy succeeded without supplying a non-empty internal user identifier.");
    }
}
