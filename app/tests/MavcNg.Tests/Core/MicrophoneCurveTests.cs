using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class MicrophoneCurveTests
{
    [Fact]
    public void ZeroMutes()
    {
        Assert.True(MicrophoneCurve.Map(0).Mute);
    }

    [Theory]
    [InlineData(0.25, 0.5)]
    [InlineData(0.5, 1.0)]
    public void LowerHalfIsTheWindowsVolume(double knob, double windows)
    {
        var s = MicrophoneCurve.Map(knob);
        Assert.False(s.Mute);
        Assert.Equal(windows, s.WindowsVolume, 6);
        Assert.Equal(0, s.GainDb, 6);
    }

    [Fact]
    public void UpperHalfKeepsWindowsAtFullAndAddsGain()
    {
        var threeQuarters = MicrophoneCurve.Map(0.75);
        Assert.Equal(1, threeQuarters.WindowsVolume, 6);
        Assert.Equal(20 * Math.Log10(1.5), threeQuarters.GainDb, 6);   // 150 %

        var full = MicrophoneCurve.Map(1);
        Assert.Equal(MicrophoneCurve.MaxGainDb, full.GainDb, 6);       // 200 %
    }

    [Fact]
    public void LoudnessNeverGoesDownAlongTheKnob()
    {
        double previous = double.MinValue;
        for (int i = 1; i <= 100; i++)
        {
            var s = MicrophoneCurve.Map(i / 100.0);
            double loudness = 20 * Math.Log10(s.WindowsVolume) + s.GainDb;
            Assert.True(loudness >= previous, $"{i}%");
            previous = loudness;
        }
    }
}
