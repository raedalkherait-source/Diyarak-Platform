using System.Security.Claims;
using Diyarak.Api.Authentication.Email;
using Diyarak.Platform.Identity;

namespace Diyarak.Api.Authentication;

public static class ClaimsPrincipalExternalIdentityExtensions
{
    /// <summary>
    /// The session a token was issued for (ADR-0098). Tokens of an external identity provider may
    /// name none, or one that is not ours.
    /// </summary>
    public static Guid? FindSessionId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return Guid.TryParse(principal.FindFirst(JwtAccessTokenIssuer.SessionIdClaim)?.Value, out Guid sessionId)
            ? sessionId
            : null;
    }

    public static bool TryGetExternalIdentity(
        this ClaimsPrincipal principal,
        out ExternalIdentity? identity)
    {
        ArgumentNullException.ThrowIfNull(principal);

        identity = null;

        Claim[] issuerClaims =
            principal.FindAll("iss").ToArray();
        Claim[] subjectClaims =
            principal.FindAll("sub").ToArray();

        if (issuerClaims.Length != 1 ||
            subjectClaims.Length != 1)
        {
            return false;
        }

        string issuer = issuerClaims[0].Value;
        string subject = subjectClaims[0].Value;

        if (string.IsNullOrWhiteSpace(issuer) ||
            string.IsNullOrWhiteSpace(subject))
        {
            return false;
        }

        identity = new ExternalIdentity(
            issuer,
            subject);

        return true;
    }
}
