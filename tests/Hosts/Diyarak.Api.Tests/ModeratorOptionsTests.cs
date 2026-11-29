using Diyarak.Api.Moderation;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ModeratorOptionsTests
{
    private static IConfiguration Config(params string[] phones) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                phones.Select((p, i) => new KeyValuePair<string, string?>(
                    $"Moderation:ModeratorPhoneNumbers:{i}", p)))
            .Build();

    [Fact]
    public void Load_returns_empty_when_no_numbers_configured()
    {
        ModeratorOptions options = ModeratorOptions.Load(
            new ConfigurationBuilder().Build());
        Assert.Empty(options.ModeratorPhoneNumbers);
    }

    [Fact]
    public void Load_parses_valid_e164_numbers()
    {
        ModeratorOptions options = ModeratorOptions.Load(
            Config("+963911234567", "+963922345678"));
        Assert.Equal(2, options.ModeratorPhoneNumbers.Count);
        Assert.Contains("+963911234567", options.ModeratorPhoneNumbers);
        Assert.Contains("+963922345678", options.ModeratorPhoneNumbers);
    }

    [Fact]
    public void Load_deduplicates_numbers()
    {
        ModeratorOptions options = ModeratorOptions.Load(
            Config("+963911234567", "+963911234567"));
        Assert.Single(options.ModeratorPhoneNumbers);
    }

    [Fact]
    public void Load_rejects_invalid_phone_number()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ModeratorOptions.Load(Config("not-a-phone")));
    }

    [Fact]
    public void Load_rejects_local_format_number()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ModeratorOptions.Load(Config("0911234567")));
    }
}
