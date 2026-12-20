using MavcNg.Audio;
using Xunit;

namespace MavcNg.Tests.Audio;

public class LevelMeterTests
{
    [Fact]
    public void ANewMeterReadsZero()
    {
        Assert.Equal(0, new LevelMeter().Percent(0));
        Assert.Equal(0, new LevelMeter().Percent(5000));
    }

    [Fact]
    public void ItReadsTheLatestValueInPercent()
    {
        var meter = new LevelMeter();
        meter.Set(0.42f, 1000);
        Assert.Equal(42, meter.Percent(1100));
        meter.Set(0.9f, 1200);
        Assert.Equal(90, meter.Percent(1300));
    }

    [Fact]
    public void AnOldReadingCountsAsSilence()
    {
        var meter = new LevelMeter();
        meter.Set(0.8f, 1000);
        Assert.Equal(80, meter.Percent(1000 + LevelMeter.StaleMs));
        Assert.Equal(0, meter.Percent(1000 + LevelMeter.StaleMs + 1));
    }

    [Fact]
    public void ValuesOutsideZeroToOneAreClamped()
    {
        var meter = new LevelMeter();
        meter.Set(4f, 0);
        Assert.Equal(100, meter.Percent(0));
        meter.Set(-1f, 0);
        Assert.Equal(0, meter.Percent(0));
    }

    [Fact]
    public void ClearingForgetsTheReading()
    {
        var meter = new LevelMeter();
        meter.Set(0.5f, 100);
        meter.Clear();
        Assert.Equal(0, meter.Percent(100));
    }
}
