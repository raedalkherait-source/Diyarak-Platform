using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class ExpandedEmailAuthErrorsTests
{
    [Fact]
    public void InvalidEmail_is_validation()
    {
        Assert.Equal(ErrorType.Validation, EmailAuthenticationErrors.InvalidEmail.Type);
        Assert.Contains("identity.email", EmailAuthenticationErrors.InvalidEmail.Code);
    }

    [Fact]
    public void InvalidCodeFormat_is_validation()
    {
        Assert.Equal(ErrorType.Validation, EmailAuthenticationErrors.InvalidCodeFormat.Type);
        Assert.Contains("identity.email", EmailAuthenticationErrors.InvalidCodeFormat.Code);
    }

    [Fact]
    public void TooManyRequests_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, EmailAuthenticationErrors.TooManyRequests.Type);
    }

    [Fact]
    public void VerificationFailed_is_validation()
    {
        Assert.Equal(ErrorType.Validation, EmailAuthenticationErrors.VerificationFailed.Type);
    }

    [Fact]
    public void ConcurrentModification_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, EmailAuthenticationErrors.ConcurrentModification.Type);
    }

    [Fact]
    public void DeliveryFailed_is_failure()
    {
        Assert.Equal(ErrorType.Failure, EmailAuthenticationErrors.DeliveryFailed.Type);
    }

    [Fact]
    public void All_codes_are_unique()
    {
        var codes = new[]
        {
            EmailAuthenticationErrors.InvalidEmail.Code,
            EmailAuthenticationErrors.InvalidCodeFormat.Code,
            EmailAuthenticationErrors.TooManyRequests.Code,
            EmailAuthenticationErrors.VerificationFailed.Code,
            EmailAuthenticationErrors.ConcurrentModification.Code,
            EmailAuthenticationErrors.DeliveryFailed.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void All_codes_use_dot_notation()
    {
        var errors = new[]
        {
            EmailAuthenticationErrors.InvalidEmail,
            EmailAuthenticationErrors.InvalidCodeFormat,
            EmailAuthenticationErrors.TooManyRequests,
            EmailAuthenticationErrors.VerificationFailed,
            EmailAuthenticationErrors.ConcurrentModification,
            EmailAuthenticationErrors.DeliveryFailed,
        };
        foreach (var e in errors)
        {
            Assert.Contains('.', e.Code);
            Assert.False(string.IsNullOrWhiteSpace(e.Description));
        }
    }

    [Fact]
    public void All_codes_start_with_identity_email_prefix()
    {
        var errors = new[]
        {
            EmailAuthenticationErrors.InvalidEmail,
            EmailAuthenticationErrors.InvalidCodeFormat,
            EmailAuthenticationErrors.TooManyRequests,
            EmailAuthenticationErrors.VerificationFailed,
            EmailAuthenticationErrors.ConcurrentModification,
            EmailAuthenticationErrors.DeliveryFailed,
        };
        foreach (var e in errors)
            Assert.StartsWith("identity.email.", e.Code);
    }

    [Fact]
    public void InvalidCodeFormat_description_mentions_digit_length()
    {
        Assert.Contains("digits", EmailAuthenticationErrors.InvalidCodeFormat.Description);
    }
}
