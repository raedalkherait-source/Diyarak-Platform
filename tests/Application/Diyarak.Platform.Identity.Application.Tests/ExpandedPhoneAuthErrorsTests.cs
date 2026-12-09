using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class ExpandedPhoneAuthErrorsTests
{
    [Fact]
    public void InvalidPhoneNumber_is_validation()
    {
        Assert.Equal(ErrorType.Validation, PhoneAuthenticationErrors.InvalidPhoneNumber.Type);
        Assert.Contains("identity.phone", PhoneAuthenticationErrors.InvalidPhoneNumber.Code);
    }

    [Fact]
    public void InvalidCodeFormat_is_validation()
    {
        Assert.Equal(ErrorType.Validation, PhoneAuthenticationErrors.InvalidCodeFormat.Type);
        Assert.Contains("identity.phone", PhoneAuthenticationErrors.InvalidCodeFormat.Code);
    }

    [Fact]
    public void TooManyRequests_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, PhoneAuthenticationErrors.TooManyRequests.Type);
    }

    [Fact]
    public void VerificationFailed_is_validation()
    {
        Assert.Equal(ErrorType.Validation, PhoneAuthenticationErrors.VerificationFailed.Type);
    }

    [Fact]
    public void ConcurrentModification_is_conflict()
    {
        Assert.Equal(ErrorType.Conflict, PhoneAuthenticationErrors.ConcurrentModification.Type);
    }

    [Fact]
    public void DeliveryFailed_is_failure()
    {
        Assert.Equal(ErrorType.Failure, PhoneAuthenticationErrors.DeliveryFailed.Type);
    }

    [Fact]
    public void All_codes_are_unique()
    {
        var codes = new[]
        {
            PhoneAuthenticationErrors.InvalidPhoneNumber.Code,
            PhoneAuthenticationErrors.InvalidCodeFormat.Code,
            PhoneAuthenticationErrors.TooManyRequests.Code,
            PhoneAuthenticationErrors.VerificationFailed.Code,
            PhoneAuthenticationErrors.ConcurrentModification.Code,
            PhoneAuthenticationErrors.DeliveryFailed.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void All_codes_use_dot_notation()
    {
        var errors = new[]
        {
            PhoneAuthenticationErrors.InvalidPhoneNumber,
            PhoneAuthenticationErrors.InvalidCodeFormat,
            PhoneAuthenticationErrors.TooManyRequests,
            PhoneAuthenticationErrors.VerificationFailed,
            PhoneAuthenticationErrors.ConcurrentModification,
            PhoneAuthenticationErrors.DeliveryFailed,
        };
        foreach (var e in errors)
        {
            Assert.Contains('.', e.Code);
            Assert.False(string.IsNullOrWhiteSpace(e.Description));
        }
    }

    [Fact]
    public void All_codes_start_with_identity_phone_prefix()
    {
        var errors = new[]
        {
            PhoneAuthenticationErrors.InvalidPhoneNumber,
            PhoneAuthenticationErrors.InvalidCodeFormat,
            PhoneAuthenticationErrors.TooManyRequests,
            PhoneAuthenticationErrors.VerificationFailed,
            PhoneAuthenticationErrors.ConcurrentModification,
            PhoneAuthenticationErrors.DeliveryFailed,
        };
        foreach (var e in errors)
            Assert.StartsWith("identity.phone.", e.Code);
    }

    [Fact]
    public void InvalidCodeFormat_description_mentions_digit_length()
    {
        Assert.Contains("digits", PhoneAuthenticationErrors.InvalidCodeFormat.Description);
    }
}
