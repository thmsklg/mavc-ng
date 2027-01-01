using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>
/// UI state for one knob card. A knob has two inputs: the physical potentiometer (Raw)
/// and the on-screen slider (Level). Both drive the same target, and each keeps the other in sync.
/// </summary>
public sealed class KnobViewModel : INotifyPropertyChanged, ITargetHolder
{
    private int _raw;
    private int _level;
    private bool _reverse;
    private readonly ObservableCollection<KnobTarget> _chosen = new();
    private Calibration _calibration = Calibration.Identity;
    private CalibrationRecorder? _recorder;

    public KnobViewModel(int index, KnobSettings settings, ObservableCollection<KnobTarget> options)
    {
        Index = index;
        Options = options;
        RemoveTargetCommand = new MavcNg.App.Helpers.RelayCommand<KnobTarget>(t => { if (t is not null) RemoveTarget(t); });
        _reverse = settings.Reverse;
        _useHardware = settings.UseHardware;
        _holdLevel = settings.HoldLevel;
        _showInOverlay = settings.ShowInOverlay;
        // A knob the knob box does not move has no reading to start from: it starts at its own level, 100 % unless set otherwise.
        if (!settings.UseHardware) _level = Math.Clamp(settings.Level ?? 100, 0, 100);
        _name = settings.Name?.Trim() ?? "";
        foreach (var t in settings.ResolvedTargets) _chosen.Add(t);
        _calibration = settings.Calibration;
    }

    public int Index { get; }

    private int _onlineTick;

    /// <summary>Changes whenever the presence table is refreshed, so the target dots redraw.</summary>
    public int OnlineTick { get => _onlineTick; private set => SetField(ref _onlineTick, value, nameof(OnlineTick)); }

    public void NotifyPresence() => OnlineTick = _onlineTick + 1;

    /// <summary>The shared list of targets. Every card points at the same list.</summary>
    public ObservableCollection<KnobTarget> Options { get; }

    private string _name = "";

    /// <summary>The name the user gave this knob, or empty.</summary>
    public string Name
    {
        get => _name;
        set => SetField(ref _name, (value ?? "").Trim(), nameof(Name), nameof(Title), nameof(LongTitle));
    }

    /// <summary>The knob's number, which never changes: "#1".</summary>
    public string IndexText => $"#{Index + 1}";

    /// <summary>The name shown when none is given: "Knob 1".</summary>
    public string DefaultName => $"Knob {Index + 1}";

    /// <summary>The name, or "Knob 1" when none is given.</summary>
    public string Title => _name.Length > 0 ? _name : DefaultName;

    /// <summary>Number and name together, for lists and the overlay: "#1 Game", or "Knob 1".</summary>
    public string LongTitle => _name.Length > 0 ? $"{IndexText} {_name}" : DefaultName;

    /// <summary>True when this knob controls something. Drives the highlight on its card.</summary>
    public bool IsAssigned => _chosen.Count > 0;

    /// <summary>Every target this knob controls. Several can be chosen at once.</summary>
    public IReadOnlyList<KnobTarget> Chosen => _chosen;

    /// <summary>Text shown on the card: the chosen targets, or "(unassigned)".</summary>
    public string ChosenText => _chosen.Count == 0 ? "(unassigned)" : string.Join(", ", _chosen.Select(t => t.ToString()));

    /// <summary>Removes one target from this knob.</summary>
    public void RemoveTarget(KnobTarget target)
    {
        if (_chosen.Remove(target))
            Changed(nameof(IsAssigned), nameof(ChosenText));
    }

    /// <summary>The remove button on each target row.</summary>
    public System.Windows.Input.ICommand RemoveTargetCommand { get; }

    /// <summary>Adds the target if it is not chosen yet, removes it if it is.</summary>
    public void ToggleTarget(KnobTarget target)
    {
        if (target.Kind == TargetKind.None) return;
        if (_chosen.Contains(target)) _chosen.Remove(target);
        else _chosen.Add(target);
        Changed(nameof(IsAssigned), nameof(ChosenText));
    }

    /// <summary>Adds a target at a given position, unless it is already chosen.</summary>
    public void InsertTarget(KnobTarget target, int index)
    {
        if (target.Kind == TargetKind.None || _chosen.Contains(target)) return;
        _chosen.Insert(Math.Clamp(index, 0, _chosen.Count), target);
        Changed(nameof(IsAssigned), nameof(ChosenText));
    }

    /// <summary>Moves the given targets, keeping their order, so they start at the position index.</summary>
    public void MoveTargets(IReadOnlyList<KnobTarget> items, int index)
    {
        var moving = items.Where(_chosen.Contains).ToList();
        if (moving.Count == 0) return;
        int before = moving.Count(t => _chosen.IndexOf(t) < index);
        foreach (KnobTarget t in moving) _chosen.Remove(t);
        index = Math.Clamp(index - before, 0, _chosen.Count);
        for (int i = 0; i < moving.Count; i++) _chosen.Insert(index + i, moving[i]);
        Changed(nameof(ChosenText));
    }

    private void Changed(params string[] names)
    {
        foreach (string n in names)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    /// <summary>The quietest sound the live level shows, in decibels below full loudness. Closer than for a microphone, so music moves it.</summary>
    private const double SoundFloorDb = 40;

    /// <summary>How far the live level falls between two readings, so it sinks instead of flickering.</summary>
    private const double SoundFall = 0.06;

    private double _soundLevel;

    /// <summary>How loud the targets are right now, 0 to 1 of the knob's level. Drawn inside its slider.</summary>
    public double SoundLevel { get => _soundLevel; private set => SetField(ref _soundLevel, value, nameof(SoundLevel)); }

    /// <summary>How loud the targets are right now, 0 to 1, whether or not the slider shows it.</summary>
    public double Loudness { get; private set; }

    /// <summary>Takes the loudness Windows measured (0..1): up at once, down step by step.</summary>
    public void SetSound(float peak, bool inSlider)
    {
        Loudness = Math.Max(MavcNg.Audio.LevelMeter.ToShare(peak, SoundFloorDb), Math.Max(Loudness - SoundFall, 0));
        SoundLevel = inSlider ? Loudness : 0;
    }

    public void ClearSound() => Loudness = SoundLevel = 0;

    /// <summary>Raw ADC reading of the potentiometer, 0..4095.</summary>
    public int Raw
    {
        get => _raw;
        private set => SetField(ref _raw, value, nameof(Raw), nameof(RawShare), nameof(RawText), nameof(HardwareText));
    }

    /// <summary>The reading as a part of its range, 0 to 1, for the bar in the knob table.</summary>
    public double RawShare => KnobMath.ToShare(Raw);

    public string RawText => $"{KnobMath.ToPercent(Raw)}%";

    /// <summary>Volume level after calibration and reverse, 0..100. Bound to the slider.</summary>
    public int Level
    {
        get => _level;
        set
        {
            if (!SetField(ref _level, Math.Clamp(value, 0, 100), nameof(Level), nameof(LevelText), nameof(LevelEdit), nameof(HardwareText)))
                return;
            LevelChangedByUser?.Invoke(this, _level);
        }
    }

    public string LevelText => $"{Level}%";

    /// <summary>The percentage as typed on the card: "60" or "60%". Setting it moves the volume to that value.</summary>
    public string LevelEdit
    {
        get => LevelText;
        set
        {
            if (int.TryParse(value.Trim().TrimEnd('%').Trim(), out int typed)) Level = typed;
            Changed(nameof(LevelEdit));
        }
    }

    /// <summary>Short badge for the card: whether a range was measured and which extras are set.</summary>
    public string CalibrationBadge
    {
        get
        {
            if (!Calibration.IsCustomized) return "not calibrated";
            if (Calibration.Off) return "calibration off";
            var extras = new List<string>();
            int start = Calibration.DeadZonePercent, end = Calibration.EndDeadZone;
            if (start > 0 || end > 0) extras.Add(start == end ? $"dead {start}%" : $"dead {start}/{end}%");
            if (Math.Abs(Calibration.Curve - 1.0) > 0.01) extras.Add($"curve {Calibration.Curve:0.0}");
            return extras.Count == 0 ? "calibrated" : string.Join(", ", extras);
        }
    }

    /// <summary>One line: the knob's position on the left, the volume sent to Windows on the right.</summary>
    public string HardwareText => $"{RawText}  →  {Level}%";


    /// <summary>Raised when the user moves the on-screen slider.</summary>
    public event EventHandler<int>? LevelChangedByUser;

    public bool Reverse
    {
        get => _reverse;
        set => SetField(ref _reverse, value, nameof(Reverse));
    }

    private volatile bool _useHardware = true;
    private volatile bool _holdLevel;
    private bool _showInOverlay = true;

    /// <summary>False: this knob is left out of the overlay, and turning it shows nothing there.</summary>
    public bool ShowInOverlay
    {
        get => _showInOverlay;
        set { if (value == _showInOverlay) return; _showInOverlay = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowInOverlay))); }
    }

    /// <summary>Its targets are checked every 2 seconds and set back to its level when a program changed them.</summary>
    public bool HoldLevel
    {
        get => _holdLevel;
        set { if (value == _holdLevel) return; _holdLevel = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HoldLevel))); }
    }

    /// <summary>False: the knob box is ignored for this knob; only the slider and presets change it.</summary>
    public bool UseHardware
    {
        get => _useHardware;
        set { if (value == _useHardware) return; _useHardware = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseHardware))); }
    }


    public Calibration Calibration
    {
        get => _calibration;
        private set => SetField(ref _calibration, value, nameof(Calibration), nameof(CalibrationText), nameof(CalibrationBadge),
            nameof(IsCalibrated), nameof(CalibrationOn));
    }

    /// <summary>True when this knob has its own range, middle, dead zone or curve, switched on or off.</summary>
    public bool IsCalibrated => Calibration.IsCustomized;

    /// <summary>
    /// The tick in the calibration list: the knob uses its calibration. Unticking keeps the values and only stops
    /// using them, so ticking again brings them back without measuring again.
    /// </summary>
    public bool CalibrationOn
    {
        get => IsCalibrated && !Calibration.Off;
        set
        {
            if (!IsCalibrated || value == CalibrationOn) return;
            Calibration = Calibration with { Off = !value };
            SetPhysical(Raw);   // show the level the knob gives now
        }
    }

    public string CalibrationText => Calibration.IsValid
        ? $"range {KnobMath.ToPercent(Calibration.Min)}–{KnobMath.ToPercent(Calibration.Max)}"
        : "not calibrated";

    public bool IsRecording => _recorder is not null;

    /// <summary>Lowest and highest values seen so far while calibrating, or null when it is not.</summary>
    public (int Min, int Max)? MeasuredRange => _recorder is { } r ? (r.Min, r.Max) : null;

    /// <summary>True while calibrating, when the knob is turned away from its middle to the side this step asks for.</summary>
    public bool IsTurned => _recorder?.IsTurned(Raw) == true;

    /// <summary>Called from the physical-input path. Updates the bar and the level, without re-sending to audio.</summary>
    public void SetPhysical(int raw)
    {
        Raw = raw;
        _recorder?.Add(raw);
        SetLevelFromHardware(LevelAt(raw));
    }

    /// <summary>The level a reading gives: calibrated, and turned around for a reversed knob.</summary>
    public int LevelAt(int raw) => KnobMath.ToLevel(Calibration.Apply(raw), Reverse);

    /// <summary>Takes over another card's reading and level, so rebuilding the cards does not show 0% until the knob moves.</summary>
    public void CopyReadingFrom(KnobViewModel other)
    {
        Raw = other.Raw;
        // The knob stands where it stood; only its direction may be another one now (changes were discarded).
        SetLevelFromHardware(UseHardware && Reverse != other.Reverse ? KnobMath.ToLevel(other.Level, reverse: true) : other.Level);
    }

    private void SetLevelFromHardware(int level)
    {
        if (_level == level) return;
        _level = level;
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(LevelEdit));
        OnPropertyChanged(nameof(HardwareText));
    }

    /// <summary>Starts measuring. The knob stands at its middle now.</summary>
    public void StartCalibration()
    {
        _recorder = new CalibrationRecorder(Raw);
        OnPropertyChanged(nameof(IsRecording));
    }

    /// <summary>True while measuring, when the knob is turned most of the way to the end this step asks for.</summary>
    public bool IsNearEnd => _recorder?.IsNearEnd(Raw) == true;

    /// <summary>The knob is all the way down now.</summary>
    public void MarkDown() => _recorder?.MarkDown(Raw);

    /// <summary>The knob is all the way up now: takes over what was measured. False, with everything as before, when it was not turned to both sides.</summary>
    public bool FinishCalibration()
    {
        var measured = _recorder?.Finish(Raw);
        CancelCalibration();
        if (measured is not var (min, max, middle)) return false;
        // Only what was measured changes; the dead zones and the curve stay.
        Calibration = (Calibration with { Min = min, Max = max, Mid = middle, Measured = true, Off = false }).Clamped();
        SetPhysical(Raw);   // the level now follows the new range
        return true;
    }

    /// <summary>Stops measuring and keeps the calibration as it was.</summary>
    public void CancelCalibration()
    {
        _recorder = null;
        OnPropertyChanged(nameof(IsRecording));
    }

    /// <summary>True when the knob stands where its middle can be: well away from both ends.</summary>
    public bool IsNearMiddle => Calibration.CanBeMiddle(Raw);

    /// <summary>Makes the place where the knob stands now its 50%. False when that is too close to one of its ends.</summary>
    public bool SetMiddle()
    {
        if (!IsNearMiddle) return false;
        Calibration = Calibration with { Mid = Raw, Off = false };
        SetPhysical(Raw);
        return true;
    }

    public void ResetCalibration() => Calibration = Calibration.Identity;

    /// <summary>Sets a complete calibration (range, middle, dead zone and curve), normally from the calibration page.</summary>
    public void ApplyCalibration(Core.Knobs.Calibration calibration) => Calibration = calibration.Clamped();

    public void ApplyTo(KnobSettings settings)
    {
        settings.Reverse = Reverse;
        settings.UseHardware = UseHardware;
        settings.HoldLevel = HoldLevel;
        settings.ShowInOverlay = ShowInOverlay;
        settings.Level = UseHardware ? null : Level;
        settings.Name = _name;
        settings.SetTargets(_chosen.ToList());
        settings.Calibration = Calibration;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, params string[] names)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        foreach (string name in names)
            OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
