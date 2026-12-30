using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class CalibrationTests
{
    /// <summary>The raw reading a knob gives at this position.</summary>
    private static int Raw(int percent) => KnobMath.FromPercent(percent);

    /// <summary>The raw reading this far along the travel that a calibration over the full range uses.</summary>
    private static int At(int percent) => percent * KnobMath.RawFull / 100;

    [Fact]
    public void IdentityLeavesValuesUnchanged()
    {
        Assert.Equal(0, Calibration.Identity.Apply(Raw(0)));
        Assert.Equal(55, Calibration.Identity.Apply(Raw(55)));
        Assert.Equal(100, Calibration.Identity.Apply(Raw(100)));
    }

    [Fact]
    public void MeasuredRangeIsStretchedToFullScale()
    {
        var c = new Calibration(Raw(4), Raw(96));
        Assert.Equal(0, c.Apply(Raw(4)));
        Assert.Equal(100, c.Apply(Raw(96)));
        Assert.Equal(50, c.Apply(Raw(50)));
    }

    [Fact]
    public void ValuesOutsideTheMeasuredRangeAreClamped()
    {
        var c = new Calibration(Raw(10), Raw(90));
        Assert.Equal(0, c.Apply(Raw(2)));
        Assert.Equal(100, c.Apply(Raw(98)));
    }

    [Fact]
    public void TooNarrowRangeIsIgnored()
    {
        var c = new Calibration(Raw(50), Raw(55));
        Assert.False(c.IsValid);
        Assert.Equal(52, c.Apply(Raw(52)));
    }

    [Fact]
    public void DeadZoneReachesBothEndsEarly()
    {
        // With a 5% dead zone, the outer 5% of travel at each end already gives 0 and 100.
        var c = new Calibration(Raw(0), Raw(100), DeadZonePercent: 5);
        Assert.Equal(0, c.Apply(At(4)));
        Assert.Equal(100, c.Apply(At(96)));
        Assert.Equal(50, c.Apply(At(50)));
    }

    [Fact]
    public void CurveBendsTheMiddleButKeepsEnds()
    {
        var linear = new Calibration(Raw(0), Raw(100));
        var bent = new Calibration(Raw(0), Raw(100), Curve: 2.0);
        Assert.Equal(0, bent.Apply(Raw(0)));
        Assert.Equal(100, bent.Apply(Raw(100)));
        Assert.True(bent.Apply(Raw(50)) < linear.Apply(Raw(50)));
    }

    [Fact]
    public void ClampedKeepsSettingsInsideAllowedRanges()
    {
        var c = new Calibration(Raw(0), Raw(100), DeadZonePercent: 50, Curve: 9).Clamped();
        Assert.Equal(Calibration.MaxDeadZonePercent, c.DeadZonePercent);
        Assert.Equal(Calibration.MaxCurve, c.Curve);
    }

    [Fact]
    public void PreviewPointsStartAtZeroAndEndAtOne()
    {
        var points = new Calibration(Raw(4), Raw(96), DeadZonePercent: 3, Curve: 1.4).PreviewPoints();
        Assert.Equal(21, points.Count);
        Assert.Equal(0.0, points[0].Y, precision: 6);
        Assert.Equal(1.0, points[^1].Y, precision: 6);
    }

    [Fact]
    public void OutputIsMonotonic()
    {
        var c = new Calibration(Raw(7), Raw(93), DeadZonePercent: 4, Curve: 0.7);
        int last = -1;
        for (int raw = 0; raw <= KnobMath.RawMax; raw++)
        {
            int v = c.Apply(raw);
            Assert.True(v >= last, $"raw {raw} gave {v}, below {last}");
            last = v;
        }
    }

    /// <summary>Plays one knob through the steps: at its middle, down, up.</summary>
    private static (int Min, int Max, int Middle)? Measure(int middle, int[] down, int[] up)
    {
        var r = new CalibrationRecorder(middle);
        foreach (int raw in down) r.Add(raw);
        r.MarkDown(down[^1]);
        foreach (int raw in up) r.Add(raw);
        return r.Finish(up[^1]);
    }

    [Fact]
    public void MiddleDownAndUpGiveTheRange()
    {
        Assert.Equal((Raw(3), Raw(95), Raw(47)), Measure(Raw(47), new[] { Raw(30), Raw(3) }, new[] { Raw(60), Raw(95) }));
        Assert.Equal((Raw(2), Raw(97), Raw(52)), Measure(Raw(52), new[] { Raw(80), Raw(97) }, new[] { Raw(40), Raw(2) }));    // wired the other way round
        Assert.Equal((Raw(0), Raw(100), Raw(50)), Measure(Raw(50), new[] { -500 }, new[] { 14000 }));
    }

    [Fact]
    public void AKnobNotTurnedToBothSidesIsNotMeasured()
    {
        Assert.Null(Measure(Raw(50), new[] { Raw(50) }, new[] { Raw(100) }));          // never down
        Assert.Null(Measure(Raw(50), new[] { Raw(0) }, new[] { Raw(0) }));             // never up
        Assert.Null(Measure(Raw(50), new[] { Raw(0), Raw(100) }, new[] { Raw(100) }));      // up already when it should be down
        Assert.Null(Measure(Raw(100), new[] { Raw(0) }, new[] { Raw(100) }));          // the middle was an end
        Assert.Null(new CalibrationRecorder(Raw(50)).Finish(Raw(100)));           // no "down" at all
    }

    [Fact]
    public void EndDeadZoneCanDifferFromTheStart()
    {
        // 2% at the start, 8% at the end: 0..2 reads 0, 92..100 reads 100.
        var c = new Calibration(Raw(0), Raw(100), DeadZonePercent: 2, DeadZoneEndPercent: 8);
        Assert.Equal(0, c.Apply(At(2)));
        Assert.Equal(100, c.Apply(At(92)));
        Assert.True(c.Apply(At(91)) < 100);
        Assert.Equal(8, c.EndDeadZone);
        Assert.False(c.DeadZonesLinked);
    }

    [Fact]
    public void MissingEndDeadZoneFollowsTheStart()
    {
        var c = new Calibration(Raw(0), Raw(100), DeadZonePercent: 5);
        Assert.True(c.DeadZonesLinked);
        Assert.Equal(5, c.EndDeadZone);
        Assert.Equal(100, c.Apply(At(95)));
    }

    [Fact]
    public void FullRangeWithNothingSetIsNotCalibrated()
    {
        Assert.False(Calibration.Identity.IsCustomized);
        Assert.True(new Calibration(Raw(4), Raw(96)).IsCustomized);
        Assert.True(new Calibration(Raw(0), Raw(100), DeadZonePercent: 1).IsCustomized);
        Assert.True(new Calibration(Raw(0), Raw(100), Curve: 1.5).IsCustomized);
        Assert.True(new Calibration(Raw(0), Raw(100), DeadZoneEndPercent: 3).IsCustomized);
    }

    [Fact]
    public void FullRangeSweepStillCountsAsCalibrated()
    {
        var swept = new Calibration(Raw(0), Raw(100), Measured: true);
        Assert.True(swept.IsCustomized);
        Assert.False(Calibration.Identity.IsCustomized);

        var source = new MavcNg.Core.Config.AppConfig();
        source.Knobs[1].Calibration = swept;
        Assert.True(MavcNg.Core.Config.AppConfig.FromJson(source.ToJson()).Knobs[1].Calibration.Measured);
    }

    [Fact]
    public void SwitchedOffCalibrationPassesReadingsThroughAndKeepsItsValues()
    {
        var on = new Calibration(Raw(10), Raw(90), DeadZonePercent: 3, Curve: 1.5);
        var off = on with { Off = true };
        Assert.Equal(50, off.Apply(Raw(50)));
        Assert.NotEqual(50, on.Apply(Raw(50)));
        Assert.True(off.IsCustomized);

        var source = new MavcNg.Core.Config.AppConfig();
        source.Knobs[0].Calibration = off;
        var loaded = MavcNg.Core.Config.AppConfig.FromJson(source.ToJson());
        Assert.Equal(off, loaded.Knobs[0].Calibration);
    }

    [Fact]
    public void EndDeadZoneSurvivesSaveAndLoad()
    {
        var source = new MavcNg.Core.Config.AppConfig();
        source.Knobs[2].Calibration = new Calibration(Raw(5), Raw(95), DeadZonePercent: 1, DeadZoneEndPercent: 6);
        source.Knobs[3].Calibration = new Calibration(Raw(5), Raw(95), DeadZonePercent: 4);

        var loaded = MavcNg.Core.Config.AppConfig.FromJson(source.ToJson());

        Assert.Equal(6, loaded.Knobs[2].Calibration.EndDeadZone);
        Assert.False(loaded.Knobs[2].Calibration.DeadZonesLinked);
        Assert.True(loaded.Knobs[3].Calibration.DeadZonesLinked);
    }

    [Theory]
    [InlineData(0, 100, 41, 0)]
    [InlineData(4, 96, 58, 0)]
    [InlineData(4, 96, 45, 5)]
    public void TheMiddleGivesFiftyAndTheEndsStay(int min, int max, int mid, int deadZone)
    {
        var c = new Calibration(Raw(min), Raw(max), DeadZonePercent: deadZone, Mid: Raw(mid));
        Assert.Equal(0, c.Apply(Raw(min)));
        Assert.Equal(50, c.Apply(Raw(mid)));
        Assert.Equal(100, c.Apply(Raw(max)));
        int last = -1;
        for (int raw = 0; raw <= KnobMath.RawMax; raw++)
        {
            int v = c.Apply(raw);
            Assert.True(v >= last, $"raw {raw} gave {v}, below {last}");
            last = v;
        }
    }

    [Fact]
    public void AMiddleAtAnEndIsNotUsed()
    {
        var c = new Calibration(Raw(0), Raw(100), Mid: Raw(3));
        Assert.False(c.HasMiddle);
        Assert.Equal(60, c.Apply(Raw(60)));
        Assert.Null(c.Clamped().Mid);
        Assert.False(c.IsCustomized);
    }

    [Fact]
    public void AMiddleWorksWithTheLargestDeadZone()
    {
        int edge = Raw(Calibration.MidMarginPercent);
        var c = new Calibration(Raw(0), Raw(100), DeadZonePercent: Calibration.MaxDeadZonePercent, Mid: edge);
        Assert.True(c.HasMiddle);
        Assert.Equal(50, c.Apply(edge));
        Assert.Equal(0, c.Apply(At(Calibration.MaxDeadZonePercent)));
    }

    [Fact]
    public void TheMiddleIsSaved()
    {
        var source = new MavcNg.Core.Config.AppConfig();
        source.Knobs[0].Calibration = new Calibration(Raw(2), Raw(97), Measured: true, Mid: Raw(46));
        var loaded = MavcNg.Core.Config.AppConfig.FromJson(source.ToJson());
        Assert.Equal(Raw(46), loaded.Knobs[0].Calibration.Mid);
        Assert.Null(loaded.Knobs[1].Calibration.Mid);
    }
}
