using Diyarak.Api.SavedSearchAlerts;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class AlertStopTokensTests
{
    private static readonly byte[] Secret = [.. Enumerable.Range(1, 48).Select(number => (byte)number)];

    [Fact]
    public void A_token_names_its_user_and_goes_into_an_address_as_it_is()
    {
        var user = Guid.NewGuid();
        string token = new AlertStopTokens(Secret).For(user);

        Assert.Matches("^[A-Za-z0-9_-]{64}$", token);
        Assert.Equal(user, new AlertStopTokens(Secret).Read(token));
    }

    [Fact]
    public void A_token_with_any_character_changed_is_refused()
    {
        var tokens = new AlertStopTokens(Secret);
        string token = tokens.For(Guid.NewGuid());

        for (int index = 0; index < token.Length; index++)
            Assert.Null(tokens.Read($"{token[..index]}{(token[index] == 'A' ? 'B' : 'A')}{token[(index + 1)..]}"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("****************************************************************")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("                                                                ")]
    public void Anything_else_is_refused(string? token) => Assert.Null(new AlertStopTokens(Secret).Read(token));
}
