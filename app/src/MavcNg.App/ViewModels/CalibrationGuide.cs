using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>Where the guided calibration of all knobs is.</summary>
public enum GuideStep { Ready, Ends, Middle, Finished }

/// <summary>
/// Calibrates every knob in one go: first turn them all from end to end, in any order, then point them all at their
/// middle and confirm once. Cancelling at any point puts every knob's calibration back.
/// </summary>
public sealed class CalibrationGuide : INotifyPropertyChanged
{
    private GuideStep _step = GuideStep.Ready;

    public GuideStep Step
    {
        get => _step;
        private set
        {
            _step = value;
            foreach (GuideRow row in Rows) row.Refresh(value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Step)));
        }
    }

    public ObservableCollection<GuideRow> Rows { get; } = new();

    public bool IsRunning => Step is GuideStep.Ends or GuideStep.Middle;

    /// <summary>At least one knob was turned from end to end, so there is something to go on with.</summary>
    public bool CanGoOn => Rows.Any(r => r.HasBothEnds);

    /// <summary>Lists the knobs that follow the knob box; the others have nothing to turn.</summary>
    public void Show(IEnumerable<KnobViewModel> knobs)
    {
        Rows.Clear();
        foreach (KnobViewModel knob in knobs.Where(k => k.UseHardware)) Rows.Add(new GuideRow(knob));
        Step = GuideStep.Ready;
    }

    public void Start()
    {
        foreach (GuideRow row in Rows) row.Start();
        Step = GuideStep.Ends;
    }

    /// <summary>Follows the knobs; called regularly while the page is shown. Goes on by itself once every knob has seen both ends.</summary>
    public void Tick(DateTime now)
    {
        foreach (GuideRow row in Rows) row.Watch(Step, now);
        if (Step == GuideStep.Ends && Rows.Count > 0 && Rows.All(r => r.HasBothEnds)) GoOn();
    }

    /// <summary>To the second step. A knob that was not turned from end to end keeps its calibration as it was.</summary>
    public void GoOn()
    {
        if (Step != GuideStep.Ends || !CanGoOn) return;
        foreach (GuideRow row in Rows.ToList())
        {
            if (row.HasBothEnds) row.Knob.StopCalibration();
            else
            {
                row.Knob.CancelCalibration();
                Rows.Remove(row);
            }
        }
        Step = GuideStep.Middle;
    }

    /// <summary>Where the knobs stand now becomes 50%. Returns the knobs left out because they stand too close to an end.</summary>
    public IReadOnlyList<KnobViewModel> SetMiddles()
    {
        if (Step != GuideStep.Middle) return Array.Empty<KnobViewModel>();
        var leftOut = Rows.Select(r => r.Knob).Where(k => !k.SetMiddle()).ToList();
        Step = GuideStep.Finished;
        return leftOut;
    }

    /// <summary>Finishes with the measured ends only.</summary>
    public void SkipMiddles()
    {
        if (Step == GuideStep.Middle) Step = GuideStep.Finished;
    }

    public void Cancel()
    {
        if (!IsRunning) return;
        foreach (GuideRow row in Rows) row.Restore();
        Step = GuideStep.Ready;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>One knob in the guided calibration: where it is, and what is still to do.</summary>
public sealed class GuideRow : INotifyPropertyChanged
{
    private Calibration _before;

    public GuideRow(KnobViewModel knob)
    {
        Knob = knob;
        _before = knob.Calibration;
    }

    public KnobViewModel Knob { get; }

    /// <summary>The knob's place on its bar, 0 to 1.</summary>
    public double Position { get; private set; }

    public bool HasBothEnds { get; private set; }

    /// <summary>Nothing left to do for this knob in this step.</summary>
    public bool Done { get; private set; }

    public string Status { get; private set; } = "";

    internal void Start()
    {
        _before = Knob.Calibration;
        HasBothEnds = false;
        Knob.StartCalibration();
    }

    internal void Restore()
    {
        Knob.CancelCalibration();
        Knob.ApplyCalibration(_before);
    }

    internal void Watch(GuideStep step, DateTime now)
    {
        if (step == GuideStep.Ends && !HasBothEnds) HasBothEnds = Knob.SweepIsDone(now);
        Refresh(step);
    }

    internal void Refresh(GuideStep step)
    {
        Position = KnobMath.ToVolume(Knob.Raw);
        (Done, Status) = step switch
        {
            GuideStep.Ends => (HasBothEnds, EndsText()),
            GuideStep.Middle => (Knob.IsNearMiddle, Knob.IsNearMiddle ? "Ready" : "Turn it to the middle"),
            GuideStep.Finished => (true, Capital(Knob.CalibrationBadge)),
            _ => (Knob.CalibrationOn, Capital(Knob.CalibrationBadge)),
        };
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));   // all of it
    }

    private string EndsText()
    {
        if (HasBothEnds) return "Both ends reached";
        if (Knob.SweepRange is not { } sweep) return "Not turned yet";
        bool low = sweep.Min <= CalibrationRecorder.EndZone, high = sweep.Max >= KnobMath.RawMax - CalibrationRecorder.EndZone;
        return low && high ? "Almost done" : low || high ? "One end reached" : "Not turned yet";
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..];

    public event PropertyChangedEventHandler? PropertyChanged;
}
