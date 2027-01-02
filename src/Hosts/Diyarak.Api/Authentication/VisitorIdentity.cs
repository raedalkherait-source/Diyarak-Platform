using Diyarak.Platform.Identity;

namespace Diyarak.Api.Authentication;

/// <summary>Who a visitor of a public route is, if they are signed in; such routes do not ask for it themselves.</summary>
internal static class VisitorIdentity
{
    internal static async Task<Guid?> FindVisitorUserIdAsync(this HttpContext httpContext) =>
        httpContext.User.TryGetExternalIdentity(out ExternalIdentity? identity) && identity is not null
            ? await httpContext.RequestServices.GetRequiredService<IExternalIdentityResolver>()
                .ResolveUserIdAsync(identity, httpContext.User.FindSessionId(), httpContext.RequestAborted)
            : null;
}
