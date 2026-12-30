using Diyarak.Api.Moderation;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ModeratorOptionsTests
{
    private static IConfiguration Config(params string[] emails) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                emails.Select((p, i) => new KeyValuePair<string, string?>(
                    $"Moderation:ModeratorEmails:{i}", p)))
            .Build();

    [Fact]
    public void Load_returns_empty_when_no_numbers_configured()
    {
        ModeratorOptions options = ModeratorOptions.Load(
            new ConfigurationBuilder().Build());
        Assert.Empty(options.ModeratorEmails);
    }

    [Fact]
    public void Load_parses_valid_e164_numbers()
    {
        ModeratorOptions options = ModeratorOptions.Load(
            Config("u963911234567@example.test", "u963922345678@example.test"));
        Assert.Equal(2, options.ModeratorEmails.Count);
        Assert.Contains("u963911234567@example.test", options.ModeratorEmails);
        Assert.Contains("u963922345678@example.test", options.ModeratorEmails);
    }

    [Fact]
    public void Load_deduplicates_numbers()
    {
        ModeratorOptions options = ModeratorOptions.Load(
            Config("u963911234567@example.test", "u963911234567@example.test"));
        Assert.Single(options.ModeratorEmails);
    }

    [Fact]
    public void Load_rejects_invalid_email()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ModeratorOptions.Load(Config("not-a-email")));
    }

    [Fact]
    public void Load_rejects_local_format_number()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ModeratorOptions.Load(Config("0911234567")));
    }
}
