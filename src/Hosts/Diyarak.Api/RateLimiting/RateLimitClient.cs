using System.Net;
using System.Net.Sockets;
using System.Security.Claims;

namespace Diyarak.Api.RateLimiting;

/// <summary>Whom a request counts for (ADR-0124).</summary>
internal static class RateLimitClient
{
    /// <summary>The signed-in user, whose token authentication has checked by now, or null.</summary>
    internal static string? UserKey(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        // The subject is unique only within its issuer.
        return httpContext.User.Identity?.IsAuthenticated == true &&
            httpContext.User.FindFirst("sub") is Claim { Value.Length: > 0 } subject
                ? $"user:{subject.Issuer}|{subject.Value}"
                : null;
    }

    /// <summary>
    /// The address. One IPv6 customer gets a whole /64 network and can use any address in it, so
    /// its first 64 bits count.
    /// </summary>
    internal static string AddressKey(IPAddress? address)
    {
        if (address is null)
            return "address:unknown";

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? $"address:{Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))}"
            : $"address:{address}";
    }
}
