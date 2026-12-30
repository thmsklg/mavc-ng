using System.Collections.ObjectModel;
using MavcNg.App.ViewModels;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

/// <summary>The guided calibration of all knobs, played through with made-up readings.</summary>
public class CalibrationGuideTests
{
    private static KnobViewModel Knob(int index, KnobSettings? settings = null) =>
        new(index, settings ?? new KnobSettings(), new ObservableCollection<KnobTarget>());

    private static CalibrationGuide Started(params KnobViewModel[] knobs)
    {
        var guide = new CalibrationGuide();
        guide.Show(knobs);
        guide.Next();
        return guide;
    }

    /// <summary>Turns the knobs to these places and presses the main button.</summary>
    private static void Confirm(CalibrationGuide guide, KnobViewModel[] knobs, params int[] raw)
    {
        for (int i = 0; i < knobs.Length; i++) knobs[i].SetPhysical(raw[i]);
        guide.Refresh();
        guide.Next();
    }

    [Fact]
    public void MiddleThenDownThenUp()
    {
        var knobs = new[] { Knob(0), Knob(1) };
        CalibrationGuide guide = Started(knobs);
        Assert.Equal(GuideStep.Middle, guide.Step);
        Confirm(guide, knobs, 44, 53);
        Assert.Equal(GuideStep.Down, guide.Step);
        Confirm(guide, knobs, 0, 2);
        Assert.Equal(GuideStep.Up, guide.Step);
        Confirm(guide, knobs, 100, 95);
        Assert.Equal(GuideStep.Finished, guide.Step);
        Assert.Empty(guide.LeftOut);
        Assert.Equal((2, 95, 53), (knobs[1].Calibration.Min, knobs[1].Calibration.Max, knobs[1].Calibration.Mid));
        Assert.All(knobs, k => Assert.Equal(100, k.Level));
        knobs[1].SetPhysical(53);
        Assert.Equal(50, knobs[1].Level);
    }

    // A pot that reads 95 may be at its end or not: only the user knows, so no reading may end a step or tick a knob.
    [Fact]
    public void NoReadingEndsAStep()
    {
        var knob = Knob(0);
        CalibrationGuide guide = Started(knob);
        Confirm(guide, new[] { knob }, 50);
        foreach (int raw in new[] { 0, 50, 100, 50 })
        {
            knob.SetPhysical(raw);
            guide.Refresh();
            Assert.Equal(GuideStep.Down, guide.Step);
            Assert.False(guide.Rows[0].Done);
        }
        knob.SetPhysical(95);
        guide.Refresh();
        Assert.Equal("Reads 95%", guide.Rows[0].Status);
    }

    [Fact]
    public void AKnobThatWasNotTurnedKeepsItsCalibration()
    {
        var before = new Calibration(5, 95, DeadZonePercent: 2, Measured: true, Mid: 47);
        var knobs = new[] { Knob(0), Knob(1, new KnobSettings { Calibration = before }) };
        CalibrationGuide guide = Started(knobs);
        Confirm(guide, knobs, 50, 50);
        Confirm(guide, knobs, 0, 50);
        Confirm(guide, knobs, 100, 100);
        Assert.Equal(new[] { knobs[1] }, guide.LeftOut);
        Assert.Equal(before, knobs[1].Calibration);
        Assert.False(knobs[1].IsRecording);
        Assert.True(knobs[0].IsCalibrated);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CancellingLeavesEverythingAsItWas(int confirmed)
    {
        var before = new Calibration(5, 95, DeadZonePercent: 2, Measured: true, Mid: 47);
        var knobs = new[] { Knob(0, new KnobSettings { Calibration = before }) };
        CalibrationGuide guide = Started(knobs);
        foreach (int raw in new[] { 50, 0 }.Take(confirmed)) Confirm(guide, knobs, raw);
        guide.Cancel();
        Assert.Equal(before, knobs[0].Calibration);
        Assert.False(knobs[0].IsRecording);
        Assert.Equal(GuideStep.Ready, guide.Step);
    }

    [Fact]
    public void AKnobThatIgnoresTheBoxIsNotAskedFor()
    {
        var guide = new CalibrationGuide();
        guide.Show(new[] { Knob(0), Knob(1, new KnobSettings { UseHardware = false }) });
        Assert.Equal(0, Assert.Single(guide.Rows).Knob.Index);
    }
}
