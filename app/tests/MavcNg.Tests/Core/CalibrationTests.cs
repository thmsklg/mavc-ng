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

    [Fact]
    public void EndDeadZoneCanDifferFromTheStart()
    {
        // 2% at the start, 8% at the end: 0..2 reads 0, 92..100 reads 100.
        var c = new Calibration(0, 100, DeadZonePercent: 2, DeadZoneEndPercent: 8);
        Assert.Equal(0, c.Apply(2));
        Assert.Equal(100, c.Apply(92));
        Assert.True(c.Apply(91) < 100);
        Assert.Equal(8, c.EndDeadZone);
        Assert.False(c.DeadZonesLinked);
    }

    [Fact]
    public void MissingEndDeadZoneFollowsTheStart()
    {
        var c = new Calibration(0, 100, DeadZonePercent: 5);
        Assert.True(c.DeadZonesLinked);
        Assert.Equal(5, c.EndDeadZone);
        Assert.Equal(100, c.Apply(95));
    }

    [Fact]
    public void FullRangeWithNothingSetIsNotCalibrated()
    {
        Assert.False(Calibration.Identity.IsCustomized);
        Assert.True(new Calibration(4, 96).IsCustomized);
        Assert.True(new Calibration(0, 100, DeadZonePercent: 1).IsCustomized);
        Assert.True(new Calibration(0, 100, Curve: 1.5).IsCustomized);
        Assert.True(new Calibration(0, 100, DeadZoneEndPercent: 3).IsCustomized);
    }

    [Fact]
    public void SweepIsDoneOnlyAfterBothEndsAndResting()
    {
        var r = new CalibrationRecorder();
        foreach (int v in new[] { 50, 40, 20, 5, 3 }) r.Add(v);
        Assert.False(r.ReachedBothEnds);              // only the bottom so far
        foreach (int v in new[] { 30, 60, 90, 97 }) r.Add(v);
        Assert.True(r.ReachedBothEnds);
        Assert.True(r.IsAtAnEnd(97));
        Assert.True(r.IsAtAnEnd(4));
        Assert.False(r.IsAtAnEnd(50));                // still turning in the middle
    }

    [Fact]
    public void SweepFinishesWhenTurnedBackOrResting()
    {
        var r = new CalibrationRecorder();
        foreach (int v in new[] { 50, 20, 2, 40, 80, 98 }) r.Add(v);
        Assert.False(r.IsDone(97, resting: false));   // still at the top, still moving
        Assert.True(r.IsDone(97, resting: true));     // stopped at the top
        Assert.True(r.IsDone(55, resting: false));    // turned back to the middle

        var half = new CalibrationRecorder();
        foreach (int v in new[] { 50, 20, 2, 40, 60 }) half.Add(v);
        Assert.False(half.IsDone(50, resting: true)); // the top was never reached
    }

    [Fact]
    public void FullRangeSweepStillCountsAsCalibrated()
    {
        var swept = new Calibration(0, 100, Measured: true);
        Assert.True(swept.IsCustomized);
        Assert.False(Calibration.Identity.IsCustomized);

        var source = new MavcNg.Core.Config.AppConfig();
        source.Knobs[1].Calibration = swept;
        Assert.True(MavcNg.Core.Config.AppConfig.FromJson(source.ToJson()).Knobs[1].Calibration.Measured);
    }

    [Fact]
    public void SwitchedOffCalibrationPassesReadingsThroughAndKeepsItsValues()
    {
        var on = new Calibration(10, 90, DeadZonePercent: 3, Curve: 1.5);
        var off = on with { Off = true };
        Assert.Equal(50, off.Apply(50));
        Assert.NotEqual(50, on.Apply(50));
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
        source.Knobs[2].Calibration = new Calibration(5, 95, DeadZonePercent: 1, DeadZoneEndPercent: 6);
        source.Knobs[3].Calibration = new Calibration(5, 95, DeadZonePercent: 4);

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
        var c = new Calibration(min, max, DeadZonePercent: deadZone, Mid: mid);
        Assert.Equal(0, c.Apply(min));
        Assert.Equal(50, c.Apply(mid));
        Assert.Equal(100, c.Apply(max));
        int last = -1;
        for (int raw = 0; raw <= 100; raw++)
        {
            int v = c.Apply(raw);
            Assert.True(v >= last, $"raw {raw} gave {v}, below {last}");
            last = v;
        }
    }

    [Fact]
    public void AMiddleAtAnEndIsNotUsed()
    {
        var c = new Calibration(0, 100, Mid: 3);
        Assert.False(c.HasMiddle);
        Assert.Equal(60, c.Apply(60));
        Assert.Null(c.Clamped().Mid);
        Assert.False(c.IsCustomized);
    }

    [Fact]
    public void AMiddleWorksWithTheLargestDeadZone()
    {
        int edge = Calibration.MidMarginPercent;
        var c = new Calibration(0, 100, DeadZonePercent: Calibration.MaxDeadZonePercent, Mid: edge);
        Assert.True(c.HasMiddle);
        Assert.Equal(50, c.Apply(edge));
        Assert.Equal(0, c.Apply(Calibration.MaxDeadZonePercent));
    }

    [Fact]
    public void TheMiddleIsSaved()
    {
        var source = new MavcNg.Core.Config.AppConfig();
        source.Knobs[0].Calibration = new Calibration(2, 97, Measured: true, Mid: 46);
        var loaded = MavcNg.Core.Config.AppConfig.FromJson(source.ToJson());
        Assert.Equal(46, loaded.Knobs[0].Calibration.Mid);
        Assert.Null(loaded.Knobs[1].Calibration.Mid);
    }
}
