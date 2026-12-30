using System.Collections.ObjectModel;
using MavcNg.App.ViewModels;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

/// <summary>The guided calibration of all knobs, played through with made-up readings.</summary>
public class CalibrationGuideTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static KnobViewModel Knob(int index, KnobSettings? settings = null) =>
        new(index, settings ?? new KnobSettings(), new ObservableCollection<KnobTarget>());

    private static CalibrationGuide Started(params KnobViewModel[] knobs)
    {
        var guide = new CalibrationGuide();
        guide.Show(knobs);
        guide.Start();
        return guide;
    }

    /// <summary>Turns a knob from one end to the other and back towards the middle.</summary>
    private static void Sweep(KnobViewModel knob, int low, int high, int then)
    {
        foreach (int raw in new[] { low, 50, high, then }) knob.SetPhysical(raw);
    }

    [Fact]
    public void AllKnobsAreCalibratedInTwoSteps()
    {
        var knobs = new[] { Knob(0), Knob(1) };
        CalibrationGuide guide = Started(knobs);

        Sweep(knobs[1], 2, 96, then: 60);
        guide.Tick(Start);
        Assert.Equal(GuideStep.Ends, guide.Step);       // the first knob was not turned yet
        Sweep(knobs[0], 0, 100, then: 40);
        guide.Tick(Start);
        Assert.Equal(GuideStep.Middle, guide.Step);     // goes on by itself

        knobs[0].SetPhysical(44);
        knobs[1].SetPhysical(53);
        Assert.Empty(guide.SetMiddles());
        Assert.Equal(GuideStep.Finished, guide.Step);
        Assert.All(knobs, k => Assert.Equal(50, k.Level));
        Assert.Equal((2, 96, 53), (knobs[1].Calibration.Min, knobs[1].Calibration.Max, knobs[1].Calibration.Mid));
    }

    [Fact]
    public void AKnobLeftAtAnEndKeepsItsMiddle()
    {
        var knobs = new[] { Knob(0), Knob(1) };
        CalibrationGuide guide = Started(knobs);
        foreach (KnobViewModel knob in knobs) Sweep(knob, 0, 100, then: 50);
        guide.Tick(Start);
        knobs[1].SetPhysical(100);

        Assert.Equal(new[] { knobs[1] }, guide.SetMiddles());
        Assert.Null(knobs[1].Calibration.Mid);
        Assert.True(knobs[1].IsCalibrated);             // its ends are still good
    }

    [Fact]
    public void GoingOnLeavesOutKnobsThatWereNotTurned()
    {
        var before = new Calibration(5, 95, Measured: true, Mid: 47);
        var knobs = new[] { Knob(0), Knob(1, new KnobSettings { Calibration = before }) };
        CalibrationGuide guide = Started(knobs);
        guide.GoOn();
        Assert.Equal(GuideStep.Ends, guide.Step);       // nothing to go on with yet

        Sweep(knobs[0], 0, 100, then: 50);
        guide.Tick(Start);
        guide.GoOn();
        Assert.Equal(GuideStep.Middle, guide.Step);
        Assert.Equal(knobs[0], Assert.Single(guide.Rows).Knob);
        guide.SetMiddles();
        Assert.Equal(before, knobs[1].Calibration);
        Assert.False(knobs[1].IsRecording);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellingPutsEverythingBack(bool inTheSecondStep)
    {
        var before = new Calibration(5, 95, DeadZonePercent: 2, Measured: true, Mid: 47);
        var knob = Knob(0, new KnobSettings { Calibration = before });
        CalibrationGuide guide = Started(knob);
        if (inTheSecondStep)
        {
            Sweep(knob, 0, 100, then: 50);
            guide.Tick(Start);
            Assert.NotEqual(before, knob.Calibration);
        }
        guide.Cancel();
        Assert.Equal(before, knob.Calibration);
        Assert.False(knob.IsRecording);
        Assert.Equal(GuideStep.Ready, guide.Step);
    }

    [Fact]
    public void AKnobThatIgnoresTheBoxIsNotAskedFor()
    {
        var guide = new CalibrationGuide();
        guide.Show(new[] { Knob(0), Knob(1, new KnobSettings { UseHardware = false }) });
        Assert.Equal(0, Assert.Single(guide.Rows).Knob.Index);
    }

    [Fact]
    public void SkippingTheMiddleKeepsTheMeasuredEnds()
    {
        var knob = Knob(0);
        CalibrationGuide guide = Started(knob);
        Sweep(knob, 3, 97, then: 50);
        guide.Tick(Start);
        guide.SkipMiddles();
        Assert.Equal(GuideStep.Finished, guide.Step);
        Assert.Equal((3, 97), (knob.Calibration.Min, knob.Calibration.Max));
        Assert.Null(knob.Calibration.Mid);
    }
}
