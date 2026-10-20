using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class CalibrationTests
{
    [Fact]
    public void IdentityLeavesValuesUnchanged()
    {
        Assert.Equal(0, Calibration.Identity.Apply(0));
        Assert.Equal(55, Calibration.Identity.Apply(55));
        Assert.Equal(100, Calibration.Identity.Apply(100));
    }

    [Fact]
    public void MeasuredRangeIsStretchedToFullScale()
    {
        var c = new Calibration(4, 96);
        Assert.Equal(0, c.Apply(4));
        Assert.Equal(100, c.Apply(96));
        Assert.Equal(50, c.Apply(50));
    }

    [Fact]
    public void ValuesOutsideTheMeasuredRangeAreClamped()
    {
        var c = new Calibration(10, 90);
        Assert.Equal(0, c.Apply(2));
        Assert.Equal(100, c.Apply(98));
    }

    [Fact]
    public void TooNarrowRangeIsIgnored()
    {
        var c = new Calibration(50, 55);
        Assert.False(c.IsValid);
        Assert.Equal(52, c.Apply(52));
    }

    [Fact]
    public void DeadZoneReachesBothEndsEarly()
    {
        // With a 5% dead zone, the outer 5% of travel at each end already gives 0 and 100.
        var c = new Calibration(0, 100, DeadZonePercent: 5);
        Assert.Equal(0, c.Apply(4));
        Assert.Equal(100, c.Apply(96));
        Assert.Equal(50, c.Apply(50));
    }

    [Fact]
    public void CurveBendsTheMiddleButKeepsEnds()
    {
        var linear = new Calibration(0, 100);
        var bent = new Calibration(0, 100, Curve: 2.0);
        Assert.Equal(0, bent.Apply(0));
        Assert.Equal(100, bent.Apply(100));
        Assert.True(bent.Apply(50) < linear.Apply(50));
    }

    [Fact]
    public void ClampedKeepsSettingsInsideAllowedRanges()
    {
        var c = new Calibration(0, 100, DeadZonePercent: 50, Curve: 9).Clamped();
        Assert.Equal(Calibration.MaxDeadZonePercent, c.DeadZonePercent);
        Assert.Equal(Calibration.MaxCurve, c.Curve);
    }

    [Fact]
    public void PreviewPointsStartAtZeroAndEndAtOne()
    {
        var points = new Calibration(4, 96, DeadZonePercent: 3, Curve: 1.4).PreviewPoints();
        Assert.Equal(21, points.Count);
        Assert.Equal(0.0, points[0].Y, precision: 6);
        Assert.Equal(1.0, points[^1].Y, precision: 6);
    }

    [Fact]
    public void OutputIsMonotonic()
    {
        var c = new Calibration(7, 93, DeadZonePercent: 4, Curve: 0.7);
        int last = -1;
        for (int raw = 0; raw <= 100; raw++)
        {
            int v = c.Apply(raw);
            Assert.True(v >= last, $"raw {raw} gave {v}, below {last}");
            last = v;
        }
    }

    [Fact]
    public void RecorderFindsExtremesOfASweep()
    {
        var r = new CalibrationRecorder();
        Assert.False(r.HasSamples);
        foreach (int v in new[] { 7, 40, 93, 61, 12 })
            r.Add(v);
        Assert.Equal(7, r.Min);
        Assert.Equal(93, r.Max);
    }

    [Fact]
    public void RecorderClampsInputs()
    {
        var r = new CalibrationRecorder();
        r.Add(-5);
        r.Add(140);
        Assert.Equal(0, r.Min);
        Assert.Equal(100, r.Max);
    }
}
