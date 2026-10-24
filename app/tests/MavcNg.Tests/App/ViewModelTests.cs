using System.Collections.ObjectModel;
using System.Globalization;
using MavcNg.App.Helpers;
using MavcNg.App.ViewModels;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

/// <summary>The knob card and preset logic that the UI binds to, without opening a window.</summary>
public class ViewModelTests
{
    private static KnobViewModel Knob(int index, KnobSettings? settings = null) =>
        new(index, settings ?? new KnobSettings(), new ObservableCollection<KnobTarget>());

    [Fact]
    public void KnobKeepsItsNumberWhenNamed()
    {
        var knob = Knob(1);
        Assert.Equal("#2", knob.IndexText);
        Assert.Equal("Knob 2", knob.Title);
        Assert.Equal("Knob 2", knob.LongTitle);

        knob.Name = "  Voice  ";
        Assert.Equal("Voice", knob.Name);
        Assert.Equal("Voice", knob.Title);
        Assert.Equal("#2 Voice", knob.LongTitle);
    }

    [Fact]
    public void KnobNameIsSaved()
    {
        var knob = Knob(0);
        knob.Name = "Game";
        var settings = new KnobSettings();
        knob.ApplyTo(settings);
        Assert.Equal("Game", settings.Name);
        Assert.Equal("Game", Knob(0, settings).Name);
    }

    [Fact]
    public void CalibrationSwitchKeepsTheValues()
    {
        var settings = new KnobSettings { Calibration = new Calibration(10, 90, Measured: true) };
        var knob = Knob(0, settings);
        Assert.True(knob.CalibrationOn);

        knob.CalibrationOn = false;
        Assert.False(knob.CalibrationOn);
        Assert.True(knob.IsCalibrated);                 // still calibrated, just not used
        Assert.Equal(10, knob.Calibration.Min);

        knob.CalibrationOn = true;
        Assert.True(knob.CalibrationOn);
    }

    [Fact]
    public void CalibrationSwitchDoesNothingOnAnUncalibratedKnob()
    {
        var knob = Knob(0);
        knob.CalibrationOn = true;
        Assert.False(knob.CalibrationOn);
    }

    [Fact]
    public void RebuiltCardKeepsTheReading()
    {
        var old = Knob(0);
        old.SetPhysical(64);
        var rebuilt = Knob(0);
        rebuilt.CopyReadingFrom(old);
        Assert.Equal(64, rebuilt.Raw);
        Assert.Equal(64, rebuilt.Level);
    }

    [Fact]
    public void SweepFinishesAfterBothEnds()
    {
        var knob = Knob(0);
        knob.StartCalibration();
        foreach (int v in new[] { 50, 20, 3, 40, 80, 97 }) knob.SetPhysical(v);
        Assert.False(knob.SweepIsDone(resting: false));
        Assert.True(knob.SweepIsDone(resting: true));
        Assert.True(knob.StopCalibration());
        Assert.True(knob.IsCalibrated);
        Assert.Equal(3, knob.Calibration.Min);
        Assert.Equal(97, knob.Calibration.Max);
    }

    [Fact]
    public void PresetListsItsKnobsAndTargets()
    {
        var knobs = new[] { Knob(0), Knob(1) };
        knobs[1].Name = "Game";
        var preset = new PresetViewModel(new PresetConfig { Name = "Boss" }, new ObservableCollection<KnobTarget>(), knobs, () => { });
        Assert.Equal("Nothing chosen yet", preset.TargetsText);

        preset.ToggleKnob(1);
        preset.ToggleTarget(KnobTarget.Master);
        Assert.Equal("#2 Game (all on it), Master volume", preset.TargetsText);

        preset.ToggleKnob(1);
        Assert.Equal("Master volume", preset.TargetsText);
    }

    [Fact]
    public void PresetSavesKnobsAndDefault()
    {
        var preset = new PresetViewModel(new PresetConfig(), new ObservableCollection<KnobTarget>(), Array.Empty<KnobViewModel>(), () => { });
        preset.ToggleKnob(4);
        preset.IsDefault = true;
        PresetConfig saved = preset.ToConfig();
        Assert.Equal(new[] { 4 }, saved.Knobs);
        Assert.True(saved.IsDefault);
    }

    [Fact]
    public void PresetChangesReportThemselves()
    {
        int changes = 0;
        var preset = new PresetViewModel(new PresetConfig(), new ObservableCollection<KnobTarget>(), Array.Empty<KnobViewModel>(), () => changes++);
        preset.Percent = 30;
        preset.ToggleKnob(0);
        preset.IsActive = true;                          // being switched on is not a saved change
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData(1000, 3, 1000 - 48)]                     // fits: fill the visible width, minus room for the "+"
    [InlineData(500, 7, 7 * 160)]                        // does not fit: 160 px per card, the row scrolls
    public void ColumnsFillOrKeepTheirMinimum(double visible, int cards, double expected)
    {
        object width = new FillOrMinimumWidth().Convert(new object[] { visible, cards }, typeof(double), "160,48", CultureInfo.InvariantCulture);
        Assert.Equal(expected, (double)width);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(149, 1)]
    [InlineData(300, 2)]
    [InlineData(620, 4)]
    public void BubblesPerLine(double width, int expected)
    {
        Assert.Equal(expected, new ColumnsForWidth().Convert(width, typeof(int), "150", CultureInfo.InvariantCulture));
    }
}
