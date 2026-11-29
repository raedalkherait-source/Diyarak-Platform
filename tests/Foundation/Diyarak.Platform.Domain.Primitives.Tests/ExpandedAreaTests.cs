namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class ExpandedAreaTests
{
    [Fact]
    public void Zero_area_is_valid()
    {
        var area = new Area(0m, AreaUnit.SquareMeter);
        Assert.Equal(0m, area.Value);
    }

    [Fact]
    public void Undefined_unit_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Area(100m, (AreaUnit)99));
    }

    [Fact]
    public void ConvertTo_rejects_undefined_target()
    {
        var area = new Area(100m, AreaUnit.SquareMeter);
        Assert.Throws<ArgumentOutOfRangeException>(() => area.ConvertTo((AreaUnit)99));
    }

    [Fact]
    public void Dunum_to_hectare()
    {
        Area result = new Area(10m, AreaUnit.Dunum).ConvertTo(AreaUnit.Hectare);
        Assert.Equal(1m, result.Value);
    }

    [Fact]
    public void Hectare_to_dunum()
    {
        Area result = new Area(1m, AreaUnit.Hectare).ConvertTo(AreaUnit.Dunum);
        Assert.Equal(10m, result.Value);
    }

    [Fact]
    public void Same_unit_conversion_is_identity()
    {
        var area = new Area(42m, AreaUnit.SquareMeter);
        Assert.Equal(42m, area.ConvertTo(AreaUnit.SquareMeter).Value);
    }

    [Fact]
    public void ToString_includes_value_and_unit()
    {
        Assert.Equal("150 SquareMeter", new Area(150m, AreaUnit.SquareMeter).ToString());
    }

    [Fact]
    public void Struct_equality()
    {
        Assert.Equal(new Area(100m, AreaUnit.Dunum), new Area(100m, AreaUnit.Dunum));
    }

    [Fact]
    public void Struct_inequality_different_value()
    {
        Assert.NotEqual(new Area(100m, AreaUnit.Dunum), new Area(200m, AreaUnit.Dunum));
    }

    [Fact]
    public void Struct_inequality_different_unit()
    {
        Assert.NotEqual(new Area(100m, AreaUnit.Dunum), new Area(100m, AreaUnit.Hectare));
    }
}
