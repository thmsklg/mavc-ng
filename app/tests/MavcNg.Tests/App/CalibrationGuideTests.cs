using System.Collections.ObjectModel;
using MavcNg.App.ViewModels;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

/// <summary>The guided calibration of all knobs, played through with made-up readings.</summary>
public class CalibrationGuideTests
{
    /// <summary>The raw reading a knob gives at this position.</summary>
    private static int Raw(int percent) => KnobMath.FromPercent(percent);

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
    private static void Confirm(CalibrationGuide guide, KnobViewModel[] knobs, params int[] percent)
    {
        for (int i = 0; i < knobs.Length; i++) knobs[i].SetPhysical(Raw(percent[i]));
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
        Assert.Equal((Raw(2), Raw(95), (int?)Raw(53)), (knobs[1].Calibration.Min, knobs[1].Calibration.Max, knobs[1].Calibration.Mid));
        Assert.All(knobs, k => Assert.Equal(100, k.Level));
        knobs[1].SetPhysical(Raw(53));
        Assert.Equal(50, knobs[1].Level);
    }

    /// <summary>A clock that only moves when told to.</summary>
    private sealed class HandClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Add(TimeSpan time) => _ticks += time.Ticks;
    }

    private static readonly TimeSpan Whole = StillCountdown.Wait + StillCountdown.Length;

    /// <summary>A guide at the step that asks for down.</summary>
    private static (CalibrationGuide, HandClock) AtDown(params KnobViewModel[] knobs)
    {
        var clock = new HandClock();
        var guide = new CalibrationGuide(clock);
        guide.Show(knobs);
        guide.Next();
        Confirm(guide, knobs, knobs.Select(_ => 50).ToArray());
        return (guide, clock);
    }

    /// <summary>The knob stands here for so long, with a refresh at the start and at the end.</summary>
    private static void Rest(CalibrationGuide guide, HandClock clock, KnobViewModel knob, int percent, TimeSpan time)
    {
        knob.SetPhysical(Raw(percent));
        guide.Refresh();
        clock.Add(time);
        guide.Refresh();
    }

    [Fact]
    public void DownAndUpEndByThemselvesAfterACountdown()
    {
        var knob = Knob(0);
        var (guide, clock) = AtDown(knob);
        Rest(guide, clock, knob, 3, StillCountdown.Wait / 2);
        Assert.Null(guide.CountdownLeft);                       // a short stop, for a new grip
        clock.Add(StillCountdown.Wait / 2 + StillCountdown.Length / 2);
        guide.Refresh();
        Assert.Equal(0.5, guide.CountdownLeft!.Value, 3);
        clock.Add(StillCountdown.Length / 2);
        guide.Refresh();
        Assert.Equal(GuideStep.Up, guide.Step);
        Assert.Null(guide.CountdownLeft);
        Rest(guide, clock, knob, 95, Whole);
        Assert.Equal(GuideStep.Finished, guide.Step);
        Assert.Equal((Raw(3), Raw(95), (int?)Raw(50)), (knob.Calibration.Min, knob.Calibration.Max, knob.Calibration.Mid));
    }

    [Fact]
    public void MovingStartsTheCountdownOver()
    {
        var knob = Knob(0);
        var (guide, clock) = AtDown(knob);
        Rest(guide, clock, knob, 10, Whole * 0.9);
        Assert.NotNull(guide.CountdownLeft);
        Rest(guide, clock, knob, 0, Whole * 0.9);
        Assert.Equal(GuideStep.Down, guide.Step);
        Rest(guide, clock, knob, 1, Whole * 0.2);               // one step of wobble is not a movement
        Assert.Equal(GuideStep.Up, guide.Step);
    }

    [Fact]
    public void NothingCountsDownUntilEveryKnobIsTurnedTheRightWay()
    {
        var knobs = new[] { Knob(0), Knob(1) };
        var (guide, clock) = AtDown(knobs);
        Rest(guide, clock, knobs[0], 0, Whole * 2);             // the other one is still at its middle
        Assert.Equal(GuideStep.Down, guide.Step);
        Rest(guide, clock, knobs[1], 35, Whole * 2);            // on its way, not even half
        Assert.Equal(GuideStep.Down, guide.Step);
        Rest(guide, clock, knobs[1], 0, Whole);
        Assert.Equal(GuideStep.Up, guide.Step);
        Rest(guide, clock, knobs[0], 100, Whole * 2);           // the other one is still down
        Assert.Equal(GuideStep.Up, guide.Step);
        Assert.Equal("Not turned yet", guide.Rows[1].Status);
    }

    [Fact]
    public void TheMiddleNeverEndsByItself()
    {
        var knob = Knob(0);
        var clock = new HandClock();
        var guide = new CalibrationGuide(clock);
        guide.Show(new[] { knob });
        guide.Next();
        Rest(guide, clock, knob, 50, Whole * 10);
        Assert.Equal(GuideStep.Middle, guide.Step);
    }

    // Stopping short of the end for too long is harmless on the way down: turning on still counts.
    [Fact]
    public void TurningFurtherAfterTheStepStillCounts()
    {
        var knob = Knob(0);
        var (guide, clock) = AtDown(knob);
        Rest(guide, clock, knob, 8, Whole);
        Assert.Equal(GuideStep.Up, guide.Step);
        knob.SetPhysical(Raw(1));
        Rest(guide, clock, knob, 98, Whole);
        Assert.Equal((Raw(1), Raw(98)), (knob.Calibration.Min, knob.Calibration.Max));
    }

    [Fact]
    public void AKnobThatWasNotTurnedKeepsItsCalibration()
    {
        var before = new Calibration(Raw(5), Raw(95), DeadZonePercent: 2, Measured: true, Mid: Raw(47));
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
        var before = new Calibration(Raw(5), Raw(95), DeadZonePercent: 2, Measured: true, Mid: Raw(47));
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
