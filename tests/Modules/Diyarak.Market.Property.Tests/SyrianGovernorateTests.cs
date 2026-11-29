using Xunit;

namespace Diyarak.Market.Property.Tests;

public sealed class SyrianGovernorateTests
{
    [Fact]
    public void Enum_has_exactly_fourteen_governorates()
    {
        string[] names = Enum.GetNames<SyrianGovernorate>();
        Assert.Equal(14, names.Length);
    }

    [Theory]
    [InlineData(SyrianGovernorate.Damascus, 1)]
    [InlineData(SyrianGovernorate.RifDimashq, 2)]
    [InlineData(SyrianGovernorate.Aleppo, 3)]
    [InlineData(SyrianGovernorate.Homs, 4)]
    [InlineData(SyrianGovernorate.Hama, 5)]
    [InlineData(SyrianGovernorate.Latakia, 6)]
    [InlineData(SyrianGovernorate.Tartus, 7)]
    [InlineData(SyrianGovernorate.Idlib, 8)]
    [InlineData(SyrianGovernorate.Daraa, 9)]
    [InlineData(SyrianGovernorate.AsSuwayda, 10)]
    [InlineData(SyrianGovernorate.Quneitra, 11)]
    [InlineData(SyrianGovernorate.DeirEzZor, 12)]
    [InlineData(SyrianGovernorate.Raqqa, 13)]
    [InlineData(SyrianGovernorate.AlHasakah, 14)]
    public void Each_governorate_has_expected_integer_value(SyrianGovernorate governorate, int expected)
    {
        Assert.Equal(expected, (int)governorate);
    }

    [Fact]
    public void All_values_are_defined_and_contiguous()
    {
        for (int i = 1; i <= 14; i++)
            Assert.True(Enum.IsDefined((SyrianGovernorate)i), $"Value {i} is not defined.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(-1)]
    public void Undefined_values_are_not_accepted(int value)
    {
        Assert.False(Enum.IsDefined((SyrianGovernorate)value));
    }
}
