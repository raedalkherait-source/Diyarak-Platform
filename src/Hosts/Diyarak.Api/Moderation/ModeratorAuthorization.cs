using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity;

namespace Diyarak.Api.Moderation;

internal sealed class ModeratorRequirement : IAuthorizationRequirement;

/// <summary>Configured moderators only: they add and remove the others (ADR-0107).</summary>
internal sealed class AdministratorRequirement : IAuthorizationRequirement;

/// <summary>Set on moderators' requests; administrators are the configured moderators.</summary>
internal sealed record ModeratorRoleFeature(bool IsAdministrator);

/// <summary>
/// Configured moderators, by verified phone number. They are also the administrators who add
/// moderators from the panel (ADR-0107).
/// </summary>
internal sealed class ModeratorOptions : IConfiguredModerators
{
    public const string SectionName = "Moderation";

    public IReadOnlySet<string> ModeratorPhoneNumbers { get; init; } = new HashSet<string>();

    public IReadOnlyList<string> PhoneNumbers => [.. ModeratorPhoneNumbers.Order(StringComparer.Ordinal)];

    public bool Contains(PhoneNumber phoneNumber) =>
        phoneNumber is not null && ModeratorPhoneNumbers.Contains(phoneNumber.Value);

    internal static ModeratorOptions Load(IConfiguration configuration)
    {
        string[] configured =
            configuration.GetSection($"{SectionName}:ModeratorPhoneNumbers").Get<string[]>() ?? [];

        var phones = new HashSet<string>(StringComparer.Ordinal);

        foreach (string phone in configured)
        {
            if (!PhoneNumber.TryCreate(phone, out PhoneNumber? parsed))
            {
                throw new InvalidOperationException(
                    $"'{SectionName}:ModeratorPhoneNumbers' contains a value that is not an E.164 phone number.");
            }

            phones.Add(parsed.Value);
        }

        return new ModeratorOptions { ModeratorPhoneNumbers = phones };
    }
}

/// <summary>
/// Resolves the token's external identity to an internal user, and whether that user is a
/// configured moderator (an administrator) or one added from the panel.
/// </summary>
internal sealed class ModeratorRoleResolver(
    IExternalIdentityResolver identityResolver,
    IPublisherPhoneLookup phoneLookup,
    IModeratorRepository moderators,
    ModeratorOptions options)
{
    /// <summary>The user and their role, or null when they are not a moderator.</summary>
    internal async Task<(Guid UserId, bool IsAdministrator)?> ResolveAsync(
        AuthorizationHandlerContext context,
        HttpContext httpContext)
    {
        if (!context.User.TryGetExternalIdentity(out ExternalIdentity? identity) || identity is null)
            return null;

        Guid? userId = await identityResolver.ResolveUserIdAsync(identity, context.User.FindSessionId(), httpContext.RequestAborted);
        if (userId is not { } id || id == Guid.Empty)
            return null;

        PhoneNumber? phone = await phoneLookup.FindVerifiedPhoneAsync(id, httpContext.RequestAborted);
        if (phone is not null && options.Contains(phone))
            return (id, true);

        // Read on every request, so removing a moderator ends their access at once.
        return await moderators.IsModeratorAsync(id, httpContext.RequestAborted) ? (id, false) : null;
    }
}

/// <summary>Succeeds for configured moderators and for those added from the panel.</summary>
internal sealed class ModeratorAuthorizationHandler(ModeratorRoleResolver roles)
    : AuthorizationHandler<ModeratorRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ModeratorRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext ||
            await roles.ResolveAsync(context, httpContext) is not { } role)
        {
            return;
        }

        httpContext.Features.Set(new AuthenticatedActorFeature(role.UserId));
        httpContext.Features.Set(new ModeratorRoleFeature(role.IsAdministrator));
        context.Succeed(requirement);
    }
}

/// <summary>Succeeds for configured moderators only.</summary>
internal sealed class AdministratorAuthorizationHandler(ModeratorRoleResolver roles)
    : AuthorizationHandler<AdministratorRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AdministratorRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext ||
            await roles.ResolveAsync(context, httpContext) is not { IsAdministrator: true } role)
        {
            return;
        }

        httpContext.Features.Set(new AuthenticatedActorFeature(role.UserId));
        httpContext.Features.Set(new ModeratorRoleFeature(true));
        context.Succeed(requirement);
    }
}
