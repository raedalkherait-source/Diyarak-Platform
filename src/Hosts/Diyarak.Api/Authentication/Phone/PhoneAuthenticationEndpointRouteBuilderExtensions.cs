using System.Text.Json;
using Diyarak.Api.Market;
using Diyarak.Api.RateLimiting;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;

namespace Diyarak.Api.Authentication.Phone;

internal static class PhoneAuthenticationEndpointRouteBuilderExtensions
{
    internal const string RequestPath = "/api/auth/phone/request";

    internal const string VerifyPath = "/api/auth/phone/verify";

    internal static IEndpointRouteBuilder MapPhoneAuthenticationEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapPost(RequestPath, RequestCodeAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.OtpPolicy)
            .WithTags("Authentication").WithSummary("Request a phone OTP code").WithName("RequestPhoneCode");

        endpoints
            .MapPost(VerifyPath, VerifyCodeAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.OtpVerifyPolicy)
            .WithTags("Authentication").WithSummary("Verify a phone OTP code").WithName("VerifyPhoneCode");

        endpoints
            .MapPost("/api/auth/session/refresh", RefreshAsync)
            .AllowAnonymous()
            .WithTags("Authentication").WithSummary("Refresh an access token").WithName("RefreshSession");

        endpoints
            .MapPost("/api/auth/session/logout", LogoutAsync)
            .AllowAnonymous()
            .WithTags("Authentication").WithSummary("Logout current session").WithName("Logout");

        endpoints
            .MapPost("/api/auth/session/logout-all", LogoutAllAsync)
            .RequireMappedUserManagement()
            .WithTags("Authentication").WithSummary("Logout all sessions").WithName("LogoutAll");

        endpoints
            .MapGet(SessionsPath, ListSessionsAsync)
            .RequireMappedUserManagement()
            .WithTags("Authentication").WithSummary("List my signed-in devices").WithName("ListSessions");

        endpoints
            .MapDelete(SessionsPath + "/{sessionId:guid}", RevokeSessionAsync)
            .RequireMappedUserManagement()
            .WithTags("Authentication").WithSummary("Sign out one of my devices").WithName("RevokeSession");

        endpoints
            .MapGet(MyPhonePath, GetMyPhoneAsync)
            .RequireMappedUserManagement()
            .WithTags("Authentication").WithSummary("Get my account's phone number").WithName("GetMyPhone");

        endpoints
            .MapPost(MyPhonePath + "/change-code", SendChangeCodeAsync)
            .RequireMappedUserManagement()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.OtpPolicy)
            .WithTags("Authentication").WithSummary("Send a code to my account's new phone number").WithName("SendPhoneChangeCode");

        endpoints
            .MapPost(MyPhonePath + "/change", ChangePhoneAsync)
            .RequireMappedUserManagement()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.OtpVerifyPolicy)
            .WithTags("Authentication").WithSummary("Move my account to a new phone number").WithName("ChangePhone");

        return endpoints;
    }

    internal const string MyPhonePath = "/api/auth/phone";

    /// <summary>The number is null for an account of an external provider.</summary>
    internal static async Task<IResult> GetMyPhoneAsync(
        IAuthenticatedActorAccessor actorAccessor,
        GetMyPhoneUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        PhoneNumber? phone = await useCase.ExecuteAsync(RequireUserId(actorAccessor), cancellationToken);
        return Results.Ok(new MyPhoneResponse(phone?.Value));
    }

    internal static async Task<IResult> SendChangeCodeAsync(
        JsonElement request,
        IAuthenticatedActorAccessor actorAccessor,
        SendPhoneChangeCodeUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        Result<DateTimeOffset> result = await useCase.ExecuteAsync(
            RequireUserId(actorAccessor),
            ReadString(request, "phoneNumber"),
            cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(value: new PhoneCodeRequestedResponse(result.Value))
            : ToProblem(result.Error, httpContext);
    }

    /// <summary>The device that asks stays signed in; the others are signed out (ADR-0269).</summary>
    internal static async Task<IResult> ChangePhoneAsync(
        JsonElement request,
        IAuthenticatedActorAccessor actorAccessor,
        ChangePhoneUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(
            RequireUserId(actorAccessor),
            httpContext.User.FindSessionId(),
            ReadString(request, "phoneNumber"),
            ReadString(request, "code"),
            cancellationToken);

        return result.IsSuccess ? Results.NoContent() : ToProblem(result.Error, httpContext);
    }

    internal const string SessionsPath = "/api/auth/sessions";

    /// <summary>Lists the caller's active sessions; the one their access token belongs to is marked current (ADR-0098).</summary>
    internal static async Task<IResult> ListSessionsAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ListMySessionsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        IReadOnlyList<MySession> sessions = await useCase.ExecuteAsync(
            RequireUserId(actorAccessor),
            httpContext.User.FindSessionId(),
            cancellationToken);

        return Results.Ok(new SessionListResponse([.. sessions.Select(session => new SessionResponse(
            session.Id,
            session.SignedInAt,
            session.LastUsedAt,
            session.ExpiresAt,
            session.Device?.Browser,
            session.Device?.Platform,
            session.IsCurrent))]));
    }

    /// <summary>Signs out one of the caller's devices. Another user's session is reported as not found.</summary>
    internal static async Task<IResult> RevokeSessionAsync(
        Guid sessionId,
        IAuthenticatedActorAccessor actorAccessor,
        RevokeMySessionUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(RequireUserId(actorAccessor), sessionId, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static Guid RequireUserId(IAuthenticatedActorAccessor actorAccessor) =>
        actorAccessor.UserId is { } userId && userId != Guid.Empty
            ? userId
            : throw new InvalidOperationException("The mapped-user policy succeeded without a user identifier.");

    internal static async Task<IResult> RefreshAsync(
        JsonElement request,
        RefreshSessionUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result<RefreshedSession> result = await useCase.ExecuteAsync(
            ReadString(request, "refreshToken"),
            cancellationToken);

        if (!result.IsSuccess)
        {
            int? statusOverride = result.Error == SessionErrors.Stale
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status401Unauthorized;
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext, statusOverride);
        }

        RefreshedSession session = result.Value;
        return Results.Ok(
            new SessionTokensResponse(
                session.AccessToken.Value,
                "Bearer",
                session.AccessToken.ExpiresAt,
                session.RefreshToken.Value,
                session.RefreshToken.ExpiresAt));
    }

    internal static async Task<IResult> LogoutAsync(
        JsonElement request,
        RevokeSessionUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        await useCase.ExecuteAsync(ReadString(request, "refreshToken"), cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> LogoutAllAsync(
        IAuthenticatedActorAccessor actorAccessor,
        RevokeAllSessionsUseCase useCase,
        CancellationToken cancellationToken)
    {
        await useCase.ExecuteAsync(RequireUserId(actorAccessor), cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> RequestCodeAsync(
        JsonElement request,
        RequestPhoneVerificationUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result<DateTimeOffset> result = await useCase.ExecuteAsync(
            ReadString(request, "phoneNumber"),
            cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(
                value: new PhoneCodeRequestedResponse(result.Value))
            : ToProblem(result.Error, httpContext);
    }

    internal static async Task<IResult> VerifyCodeAsync(
        JsonElement request,
        VerifyPhoneUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        // Reduced to the browser family and system before it is stored (ADR-0098).
        Result<PhoneSignInResult> result = await useCase.ExecuteAsync(
            ReadString(request, "phoneNumber"),
            ReadString(request, "code"),
            httpContext.Request.Headers.UserAgent.ToString(),
            cancellationToken);

        if (!result.IsSuccess)
            return ToProblem(result.Error, httpContext);

        PhoneSignInResult signIn = result.Value;

        return Results.Ok(
            new PhoneSignInResponse(
                signIn.AccessToken.Value,
                "Bearer",
                signIn.AccessToken.ExpiresAt,
                signIn.UserId,
                signIn.IsNewUser,
                signIn.RefreshToken?.Value,
                signIn.RefreshToken?.ExpiresAt));
    }

    private static string? ReadString(JsonElement request, string propertyName) =>
        request.ValueKind == JsonValueKind.Object &&
        request.TryGetProperty(propertyName, out JsonElement value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    internal static IResult ToProblem(Error error, HttpContext httpContext)
    {
        int? statusCodeOverride =
            error == PhoneAuthenticationErrors.TooManyRequests || error == PhoneAuthenticationErrors.DailyLimitReached
                ? StatusCodes.Status429TooManyRequests
            : error.Type == ErrorType.Failure ? StatusCodes.Status503ServiceUnavailable
            : null;

        return ErrorResultMapper.ToProblemResult(error, httpContext, statusCodeOverride);
    }

    internal sealed record MyPhoneResponse(string? PhoneNumber);

    internal sealed record PhoneCodeRequestedResponse(
        DateTimeOffset ExpiresAt);

    internal sealed record PhoneSignInResponse(
        string AccessToken,
        string TokenType,
        DateTimeOffset ExpiresAt,
        Guid UserId,
        bool IsNewUser,
        string? RefreshToken,
        DateTimeOffset? RefreshTokenExpiresAt);

    internal sealed record SessionListResponse(IReadOnlyList<SessionResponse> Items);

    internal sealed record SessionResponse(
        Guid Id,
        DateTimeOffset SignedInAt,
        DateTimeOffset LastUsedAt,
        DateTimeOffset ExpiresAt,
        SessionBrowser? Browser,
        SessionPlatform? Platform,
        bool IsCurrent);

    internal sealed record SessionTokensResponse(
        string AccessToken,
        string TokenType,
        DateTimeOffset ExpiresAt,
        string RefreshToken,
        DateTimeOffset RefreshTokenExpiresAt);
}
