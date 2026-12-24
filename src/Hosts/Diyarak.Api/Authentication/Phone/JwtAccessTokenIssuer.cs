using System.Security.Claims;
using Diyarak.Platform.Identity.Application;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Diyarak.Api.Authentication.Phone;

internal sealed class JwtAccessTokenIssuer(
    PhoneAuthenticationOptions options,
    TimeProvider timeProvider)
    : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public string Issuer => options.Issuer;

    /// <summary>Claim naming the session a token was issued for, so the API can tell the current device (ADR-0098).</summary>
    internal const string SessionIdClaim = "sid";

    public IssuedAccessToken Issue(Guid userId, Guid? sessionId = null)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User identifier cannot be empty.",
                nameof(userId));
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset expiresAt = now.Add(options.AccessTokenLifetime);

        List<Claim> claims =
        [
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString("D")),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        ];
        if (sessionId is { } id)
            claims.Add(new Claim(SessionIdClaim, id.ToString("D")));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            TokenType = "at+jwt",
            Subject = new ClaimsIdentity(claims),
            SigningCredentials = new SigningCredentials(
                CreateSigningKey(options),
                SecurityAlgorithms.HmacSha256),
        };

        return new IssuedAccessToken(
            _handler.CreateToken(descriptor),
            expiresAt);
    }

    internal static SymmetricSecurityKey CreateSigningKey(
        PhoneAuthenticationOptions options) =>
        new(options.SigningKeyBytes);
}
