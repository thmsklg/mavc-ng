using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>Where a guided calibration is. The steps come in this order.</summary>
public enum GuideStep { Ready, Middle, Down, Up, Finished }

/// <summary>
/// Calibrates knobs, all together or a single one: point them at their middle, turn them all the way down, then all the way up.
/// The user ends the middle step. Down and up end by themselves once every knob is turned that way and stands still, after a
/// countdown that any movement stops; the button does the same at once. Nothing changes before the last step is done, so
/// cancelling leaves every knob as it was.
/// </summary>
public sealed class CalibrationGuide : INotifyPropertyChanged
{
    private const int StepCount = 3;
    private readonly TimeProvider _clock;
    private readonly long _start;
    private readonly StillCountdown _countdown = new();
    private GuideStep _step = GuideStep.Ready;

    public CalibrationGuide(TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _start = _clock.GetTimestamp();
    }

    /// <summary>What is left before the step ends by itself, 1 to 0. Null while nothing counts down.</summary>
    public double? CountdownLeft => _countdown.Left;

    public GuideStep Step
    {
        get => _step;
        private set
        {
            _step = value;
            _countdown.Reset();
            foreach (GuideRow row in Rows) row.Refresh(value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Step)));
        }
    }

    public ObservableCollection<GuideRow> Rows { get; } = new();

    public bool IsRunning => Step is GuideStep.Middle or GuideStep.Down or GuideStep.Up;

    /// <summary>The knobs that kept their old calibration, because they were not turned to both sides of their middle.</summary>
    public IReadOnlyList<KnobViewModel> LeftOut { get; private set; } = Array.Empty<KnobViewModel>();

    /// <summary>Lists the knobs that follow the knob box; the others have nothing to turn.</summary>
    public void Show(IEnumerable<KnobViewModel> knobs)
    {
        Cancel();
        Rows.Clear();
        foreach (KnobViewModel knob in knobs.Where(k => k.UseHardware)) Rows.Add(new GuideRow(knob));
        LeftOut = Array.Empty<KnobViewModel>();
        Step = GuideStep.Ready;
    }

    /// <summary>The main button: starts, or takes the knobs as they stand now and goes to the next step.</summary>
    public void Next()
    {
        switch (Step)
        {
            case GuideStep.Middle:
                foreach (GuideRow row in Rows) row.Knob.StartCalibration();
                break;
            case GuideStep.Down:
                foreach (GuideRow row in Rows) row.Knob.MarkDown();
                break;
            case GuideStep.Up:
                LeftOut = Rows.Select(r => r.Knob).Where(k => !k.FinishCalibration()).ToList();
                break;
            case GuideStep.Finished:
                LeftOut = Array.Empty<KnobViewModel>();
                break;
        }
        Step = Step == GuideStep.Finished ? GuideStep.Middle : Step + 1;
    }

    /// <summary>Shows where the knobs are, and ends the step when its countdown is over; called regularly while the page is shown.</summary>
    public void Refresh()
    {
        foreach (GuideRow row in Rows) row.Refresh(Step);
        if (Step is GuideStep.Down or GuideStep.Up && Rows.Count > 0 && Rows.All(r => r.Knob.IsNearEnd))
            _countdown.Update(_clock.GetElapsedTime(_start), Rows.Select(r => r.Knob.Raw).ToList());
        else
            _countdown.Reset();
        if (_countdown.IsOver) Next();
    }

    public void Cancel()
    {
        if (!IsRunning) return;
        foreach (GuideRow row in Rows) row.Knob.CancelCalibration();
        Step = GuideStep.Ready;
    }

    /// <summary>What a running step asks for: a heading, a line of help and the main button. Knobs is "every knob" or "the knob".</summary>
    public (string Heading, string Text, string Button) Instructions(string knobs) => Step switch
    {
        GuideStep.Down when CountdownLeft is not null => (Numbered(Down), "Keep still: the next step comes by itself.", "Next"),
        GuideStep.Up when CountdownLeft is not null => (Numbered(Up), "Keep still: this finishes by itself.", "Finish"),
        GuideStep.Middle => (Numbered("the middle"), $"Point {knobs} at its middle. Look at the box, not at the screen.", "Next"),
        GuideStep.Down => (Numbered(Down), $"Turn {knobs} down as far as it goes, then let go.", "Next"),
        GuideStep.Up => (Numbered(Up), $"Turn {knobs} up as far as it goes, then let go.", "Finish"),
        _ => ("", "", ""),
    };

    private const string Down = "all the way down";
    private const string Up = "all the way up";

    private string Numbered(string what) => $"Step {(int)Step} of {StepCount}: {what}";

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>One knob in the guided calibration: where it is, and what is known about it.</summary>
public sealed class GuideRow : INotifyPropertyChanged
{
    public GuideRow(KnobViewModel knob) => Knob = knob;

    public KnobViewModel Knob { get; }

    /// <summary>The knob's place on its bar, 0 to 1.</summary>
    public double Position { get; private set; }

    /// <summary>The knob uses a calibration. Never ticked during the steps, because nothing is taken over before the last one.</summary>
    public bool Done { get; private set; }

    /// <summary>During the steps the reading itself, so it can be compared with the knob.</summary>
    public string Status { get; private set; } = "";

    internal void Refresh(GuideStep step)
    {
        Position = Math.Clamp(Knob.Raw / (double)KnobMath.RawMax, 0, 1);
        (Done, Status) = step switch
        {
            GuideStep.Middle => (false, $"Reads {Knob.RawText}"),
            GuideStep.Down or GuideStep.Up => (false, Knob.IsTurned ? $"Reads {Knob.RawText}" : "Not turned yet"),
            _ => (Knob.CalibrationOn, Capital(Knob.CalibrationBadge)),
        };
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));   // all of it
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..];

    public event PropertyChangedEventHandler? PropertyChanged;
}
