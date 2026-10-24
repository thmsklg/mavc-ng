using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class MicrophoneCurveTests
{
    // The Razer Seiren Mini reports -8..+10 dB; a headset microphone often -83..0 dB.
    private const double RazerMin = -8, RazerMax = 10;
    private const double HeadsetMin = -83, HeadsetMax = 0;

    [Fact]
    public void ZeroMutes()
    {
        Assert.Null(MicrophoneCurve.TargetDb(0, RazerMin, RazerMax));
    }

    [Theory]
    [InlineData(RazerMin, RazerMax)]
    [InlineData(HeadsetMin, HeadsetMax)]
    public void HalfwayIsNormal(double min, double max)
    {
        Assert.Equal(0, MicrophoneCurve.TargetDb(0.5, min, max)!.Value, 3);
    }

    [Fact]
    public void QuarterIsHalfTheSignal()
    {
        Assert.Equal(-6.02, MicrophoneCurve.TargetDb(0.25, HeadsetMin, HeadsetMax)!.Value, 2);
    }

    [Fact]
    public void LowerHalfStaysInsideTheDeviceRange()
    {
        // -20 dB would be wanted at 5 %, but the Razer cannot go below -8 dB.
        Assert.Equal(RazerMin, MicrophoneCurve.TargetDb(0.05, RazerMin, RazerMax)!.Value, 3);
    }

    [Fact]
    public void TopIsTwiceTheSignalWhenTheDeviceAllowsIt()
    {
        Assert.Equal(MicrophoneCurve.MaxGainDb, MicrophoneCurve.TargetDb(1, RazerMin, RazerMax)!.Value, 3);
        Assert.Equal(20 * Math.Log10(1.5), MicrophoneCurve.TargetDb(0.75, RazerMin, RazerMax)!.Value, 3);
    }

    [Fact]
    public void UpperHalfStaysNormalWithoutHeadroom()
    {
        Assert.Equal(0, MicrophoneCurve.TargetDb(1, HeadsetMin, HeadsetMax)!.Value, 3);
        Assert.Equal(0, MicrophoneCurve.AvailableGainDb(HeadsetMin, HeadsetMax), 3);
    }

    [Fact]
    public void UpperHalfStopsAtTheDeviceMaximum()
    {
        Assert.Equal(3, MicrophoneCurve.TargetDb(1, -10, 3)!.Value, 3);
        Assert.Equal(3, MicrophoneCurve.AvailableGainDb(-10, 3), 3);
    }

    [Fact]
    public void CurveNeverGoesDown()
    {
        double previous = double.MinValue;
        for (int i = 1; i <= 100; i++)
        {
            double db = MicrophoneCurve.TargetDb(i / 100.0, RazerMin, RazerMax)!.Value;
            Assert.True(db >= previous, $"{i}%: {db} < {previous}");
            previous = db;
        }
    }
}
