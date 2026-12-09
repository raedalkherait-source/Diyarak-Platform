using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Property.Tests;

public sealed class ExpandedPropertyEnumTests
{
    [Theory]
    [InlineData(PropertyCategory.Apartment, 1)]
    [InlineData(PropertyCategory.House, 2)]
    [InlineData(PropertyCategory.Plot, 3)]
    [InlineData(PropertyCategory.InvestmentProperty, 4)]
    [InlineData(PropertyCategory.GarageOrParkingSpace, 5)]
    [InlineData(PropertyCategory.CommercialProperty, 6)]
    public void PropertyCategory_values(PropertyCategory category, int expected)
    {
        Assert.Equal(expected, (int)category);
    }

    [Fact]
    public void PropertyCategory_has_exactly_6_members()
    {
        Assert.Equal(6, Enum.GetValues<PropertyCategory>().Length);
    }

    [Fact]
    public void PropertyCategory_all_defined()
    {
        foreach (PropertyCategory c in Enum.GetValues<PropertyCategory>())
            Assert.True(Enum.IsDefined(c));
    }

    [Theory]
    [InlineData(FinishingLevel.Unfinished, 1)]
    [InlineData(FinishingLevel.PartiallyFinished, 2)]
    [InlineData(FinishingLevel.Standard, 3)]
    [InlineData(FinishingLevel.Deluxe, 4)]
    [InlineData(FinishingLevel.SuperDeluxe, 5)]
    public void FinishingLevel_values(FinishingLevel level, int expected)
    {
        Assert.Equal(expected, (int)level);
    }

    [Fact]
    public void FinishingLevel_has_exactly_5_members()
    {
        Assert.Equal(5, Enum.GetValues<FinishingLevel>().Length);
    }

    [Theory]
    [InlineData(FurnishingQuality.Simple, 1)]
    [InlineData(FurnishingQuality.Normal, 2)]
    [InlineData(FurnishingQuality.Upscale, 3)]
    [InlineData(FurnishingQuality.Luxury, 4)]
    public void FurnishingQuality_values(FurnishingQuality quality, int expected)
    {
        Assert.Equal(expected, (int)quality);
    }

    [Fact]
    public void FurnishingQuality_has_exactly_4_members()
    {
        Assert.Equal(4, Enum.GetValues<FurnishingQuality>().Length);
    }

    [Theory]
    [InlineData(CommercialPropertySubtype.OfficeOrPractice, 1)]
    [InlineData(CommercialPropertySubtype.RestaurantOrHotel, 2)]
    [InlineData(CommercialPropertySubtype.HallOrProduction, 3)]
    [InlineData(CommercialPropertySubtype.Retail, 4)]
    [InlineData(CommercialPropertySubtype.CommercialPlot, 5)]
    public void CommercialPropertySubtype_values(CommercialPropertySubtype subtype, int expected)
    {
        Assert.Equal(expected, (int)subtype);
    }

    [Fact]
    public void CommercialPropertySubtype_has_exactly_5_members()
    {
        Assert.Equal(5, Enum.GetValues<CommercialPropertySubtype>().Length);
    }

    [Theory]
    [InlineData(LegalTitleType.GreenTitleDeed, 1)]
    [InlineData(LegalTitleType.AgriculturalTitleDeed, 2)]
    [InlineData(LegalTitleType.TitleDeedShares, 3)]
    [InlineData(LegalTitleType.CourtRuling, 4)]
    [InlineData(LegalTitleType.NotarizedPowerOfAttorney, 5)]
    [InlineData(LegalTitleType.HousingCooperativeAllocation, 6)]
    [InlineData(LegalTitleType.KeyMoneyTenancy, 7)]
    public void LegalTitleType_values(LegalTitleType type, int expected)
    {
        Assert.Equal(expected, (int)type);
    }

    [Fact]
    public void LegalTitleType_has_exactly_7_members()
    {
        Assert.Equal(7, Enum.GetValues<LegalTitleType>().Length);
    }

    [Theory]
    [InlineData(PropertyFeature.FittedKitchen, 1)]
    [InlineData(PropertyFeature.Elevator, 2)]
    [InlineData(PropertyFeature.BalconyOrTerrace, 3)]
    [InlineData(PropertyFeature.GuestToilet, 4)]
    [InlineData(PropertyFeature.GardenOrSharedGardenUse, 5)]
    [InlineData(PropertyFeature.Basement, 6)]
    [InlineData(PropertyFeature.StepFreeAccess, 7)]
    [InlineData(PropertyFeature.SuitableForVacationRental, 8)]
    [InlineData(PropertyFeature.HistoricMonument, 9)]
    [InlineData(PropertyFeature.GarageOrParkingSpace, 10)]
    [InlineData(PropertyFeature.SolarPowerSystem, 11)]
    [InlineData(PropertyFeature.GeneratorSubscription, 12)]
    [InlineData(PropertyFeature.WaterTank, 13)]
    [InlineData(PropertyFeature.WaterWell, 14)]
    [InlineData(PropertyFeature.CentralHeating, 15)]
    [InlineData(PropertyFeature.AirConditioning, 16)]
    [InlineData(PropertyFeature.Furnished, 17)]
    [InlineData(PropertyFeature.SecurityGuard, 18)]
    public void PropertyFeature_values(PropertyFeature feature, int expected)
    {
        Assert.Equal(expected, (int)feature);
    }

    [Fact]
    public void PropertyFeature_has_exactly_18_members()
    {
        Assert.Equal(18, Enum.GetValues<PropertyFeature>().Length);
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
    public void SyrianGovernorate_values(SyrianGovernorate gov, int expected)
    {
        Assert.Equal(expected, (int)gov);
    }

    [Fact]
    public void SyrianGovernorate_has_exactly_14_members()
    {
        Assert.Equal(14, Enum.GetValues<SyrianGovernorate>().Length);
    }

    [Theory]
    [InlineData(AreaUnit.SquareMeter, 1)]
    [InlineData(AreaUnit.SquareFoot, 2)]
    [InlineData(AreaUnit.Hectare, 3)]
    [InlineData(AreaUnit.Dunum, 4)]
    public void AreaUnit_values(AreaUnit unit, int expected)
    {
        Assert.Equal(expected, (int)unit);
    }

    [Fact]
    public void AreaUnit_has_exactly_4_members()
    {
        Assert.Equal(4, Enum.GetValues<AreaUnit>().Length);
    }

    [Fact]
    public void Undefined_PropertyCategory_is_not_defined()
    {
        Assert.False(Enum.IsDefined((PropertyCategory)0));
        Assert.False(Enum.IsDefined((PropertyCategory)99));
    }

    [Fact]
    public void Undefined_FinishingLevel_is_not_defined()
    {
        Assert.False(Enum.IsDefined((FinishingLevel)0));
    }

    [Fact]
    public void Undefined_FurnishingQuality_is_not_defined()
    {
        Assert.False(Enum.IsDefined((FurnishingQuality)0));
    }

    [Fact]
    public void Undefined_LegalTitleType_is_not_defined()
    {
        Assert.False(Enum.IsDefined((LegalTitleType)0));
        Assert.False(Enum.IsDefined((LegalTitleType)8));
    }

    [Fact]
    public void All_PropertyFeature_values_are_contiguous_1_to_18()
    {
        int[] values = Enum.GetValues<PropertyFeature>().Select(f => (int)f).Order().ToArray();
        Assert.Equal(Enumerable.Range(1, 18).ToArray(), values);
    }
}
