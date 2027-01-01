using Diyarak.Market.Application.Moderation;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Diyarak.Api;

/// <summary>Tells the monitor outside the server whether sign-in codes go out (ADR-0303).</summary>
internal sealed class SignInCodesHealthCheck(IServiceScopeFactory scopes, TimeProvider timeProvider) : IHealthCheck
{
    internal const string Tag = "sign-in";

    /// <summary>Anybody may ask as often as they like, so the database is asked only now and then.</summary>
    private static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(1);

    private Answer? _last;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        Answer? answer = Volatile.Read(ref _last);
        if (answer is null || now >= answer.Until)
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            bool sent = await scope.ServiceProvider.GetRequiredService<CheckSignInCodesUseCase>().ExecuteAsync(cancellationToken);
            answer = new Answer(sent, now + KeptFor);
            Volatile.Write(ref _last, answer);
        }

        return answer.CodesAreSent ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }

    private sealed record Answer(bool CodesAreSent, DateTimeOffset Until);
}
