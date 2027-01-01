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

    [Theory]
    [InlineData(1f, 100)]
    [InlineData(0.1f, 67)]
    [InlineData(0.01f, 33)]
    [InlineData(0.001f, 0)]
    [InlineData(0f, 0)]
    public void ThePercentageFollowsDecibels(float peak, int percent) => Assert.Equal(percent, LevelMeter.ToPercent(peak));

    [Fact]
    public void AQuietVoiceIsHeardAndAQuietRoomIsNot()
    {
        Assert.True(LevelMeter.ToPercent(0.03f) >= LevelMeter.HeardPercent);
        Assert.True(LevelMeter.ToPercent(0.003f) < LevelMeter.HeardPercent);
    }

    [Fact]
    public void ALoudPieceIsNotHiddenByTheQuietPiecesRightAfterIt()
    {
        var meter = new LevelMeter();
        meter.Set(0.5f, 1000);
        for (long t = 1003; t <= 1100; t += 3) meter.Set(0f, t);
        Assert.Equal(LevelMeter.ToPercent(0.5f), meter.Percent(1100));   // the list reads it every 100 ms
    }

    [Fact]
    public void ItGoesDownAgainWhenItGetsQuiet()
    {
        var meter = new LevelMeter();
        for (long t = 1000; t <= 1000 + 3 * LevelMeter.WindowMs; t += 10) meter.Set(t == 1000 ? 0.9f : 0f, t);
        Assert.Equal(0, meter.Percent(1000 + 3 * LevelMeter.WindowMs));
    }

    [Fact]
    public void AnOldReadingCountsAsSilence()
    {
        var meter = new LevelMeter();
        meter.Set(1f, 1000);
        Assert.Equal(100, meter.Percent(1000 + LevelMeter.StaleMs));
        Assert.Equal(0, meter.Percent(1000 + LevelMeter.StaleMs + 1));
    }

    [Fact]
    public void ValuesOutsideZeroToOneAreClamped()
    {
        var meter = new LevelMeter();
        meter.Set(4f, 0);
        Assert.Equal(100, meter.Percent(0));
        meter = new LevelMeter();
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
        meter.Set(0f, 110);
        Assert.Equal(0, meter.Percent(110));
    }

    [Theory]
    [InlineData(1f, 1)]
    [InlineData(0.1f, 0.5)]
    [InlineData(0.01f, 0)]
    [InlineData(0f, 0)]
    public void AScaleWithACloserFloorStartsAtLouderSounds(float peak, double share) =>
        Assert.Equal(share, LevelMeter.ToShare(peak, floorDb: 40), 3);
}
