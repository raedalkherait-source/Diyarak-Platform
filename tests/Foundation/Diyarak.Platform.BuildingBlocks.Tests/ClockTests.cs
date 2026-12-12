namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ClockTests
{
    [Fact]
    public void System_time_provider_returns_utc() =>
        Assert.Equal(TimeSpan.Zero, TimeProvider.System.GetUtcNow().Offset);
}
