using System.Collections.ObjectModel;
using System.ComponentModel;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>One volume preset on the Presets page. Edits go straight to the owner, which marks the state as changed.</summary>
public sealed class PresetViewModel : INotifyPropertyChanged, ITargetHolder, IKnobPicker
{
    private readonly Action _changed;
    private readonly IReadOnlyList<KnobViewModel> _knobs;
    private bool _isActive;
    private string _name;
    private int _percent;
    private string _hotkey;
    private bool _enabled = true;

    public PresetViewModel(PresetConfig config, ObservableCollection<KnobTarget> options, IReadOnlyList<KnobViewModel> knobs, Action changed)
    {
        _changed = changed;
        _knobs = knobs;
        foreach (int k in config.Knobs.Distinct()) if (k >= 0) Knobs.Add(k);
        Options = options;
        _name = config.Name;
        _percent = Math.Clamp(config.Percent, 0, 100);
        _hotkey = config.Hotkey;
        _enabled = config.Enabled;
        foreach (TargetEntry entry in config.Targets)
        {
            KnobTarget t = entry.ToKnobTarget();
            if (t.Kind != TargetKind.None) Targets.Add(t);
        }
    }

    public ObservableCollection<KnobTarget> Options { get; }

    /// <summary>The targets this preset sets.</summary>
    public ObservableCollection<KnobTarget> Targets { get; } = new();

    IReadOnlyList<KnobTarget> ITargetHolder.Chosen => Targets;

    /// <summary>Whole knobs this preset sets (0-based). Everything on such a knob when the preset is applied.</summary>
    public ObservableCollection<int> Knobs { get; } = new();

    public IReadOnlyList<KnobViewModel> KnobChoices => _knobs;

    public bool HasKnob(int index) => Knobs.Contains(index);

    public void ToggleKnob(int index)
    {
        if (!Knobs.Remove(index)) Knobs.Add(index);
        Notify(nameof(TargetsText));
        _changed();
    }

    /// <summary>True while the preset is switched on by its hotkey; pressing it again switches it off. Not saved.</summary>
    public bool IsActive
    {
        get => _isActive;
        set { if (value == _isActive) return; _isActive = value; Notify(nameof(IsActive)); Notify(nameof(SwitchTip)); }
    }

    /// <summary>The targets this preset sets directly, and their volume just before it changed them. Filled while it is on.</summary>
    public Dictionary<KnobTarget, float?> Before { get; } = new();

    /// <summary>The knobs this preset turned, and the level each had just before. Filled while it is on.</summary>
    public Dictionary<int, int> KnobsBefore { get; } = new();

    /// <summary>The knobs' names changed: refresh the summary line.</summary>
    public void RefreshTargetsText() => Notify(nameof(TargetsText));

    public string Name
    {
        get => _name;
        set => Edit(ref _name, value, nameof(Name));
    }

    public int DefaultPercent { get; } = new PresetConfig().Percent;

    public int Percent
    {
        get => _percent;
        set => Edit(ref _percent, Math.Clamp(value, 0, 100), nameof(Percent), nameof(SwitchTip));
    }

    /// <summary>The hotkey, such as Ctrl+Alt+B. Empty when none is set.</summary>
    public string Hotkey
    {
        get => _hotkey;
        set { _refused = false; Edit(ref _hotkey, value, nameof(Hotkey), nameof(HotkeyText), nameof(SwitchTip)); }
    }

    private bool _refused;

    /// <summary>A combination was pressed that would block typing: the box says so until the next key combination.</summary>
    public void RefuseHotkey()
    {
        _refused = true;
        Notify(nameof(HotkeyText));
    }

    private bool _navSelected;

    /// <summary>True for the preset shown on the presets page. Only the navigation style reads it.</summary>
    public bool IsNavSelected { get => _navSelected; set { _navSelected = value; Notify(nameof(IsNavSelected)); } }

    public bool Enabled
    {
        get => _enabled;
        set => Edit(ref _enabled, value, nameof(Enabled));
    }

    public string HotkeyText => _refused ? "Add Ctrl, Alt or Win: that key alone would block typing"
        : string.IsNullOrEmpty(_hotkey) ? "Click, then press a key combination" : HotkeyHost.Readable(_hotkey);

    /// <summary>What a click on the preset's button on Home does, with its hotkey.</summary>
    public string SwitchTip => (IsActive ? "On. Click to put everything back." : $"Sets {TargetsText} to {Percent}%.")
        + (string.IsNullOrEmpty(_hotkey) ? "" : $" Hotkey: {HotkeyHost.Readable(_hotkey)}");

    /// <summary>The targets as one line, for the card.</summary>
    public string TargetsText
    {
        get
        {
            var parts = Knobs.OrderBy(k => k).Where(k => k < _knobs.Count).Select(k => _knobs[k].LongTitle + " (knob)")
                .Concat(Targets.Select(t => t.ToString())).ToList();
            return parts.Count == 0 ? "Nothing chosen yet" : string.Join(", ", parts);
        }
    }

    public void ToggleTarget(KnobTarget target)
    {
        if (target.Kind == TargetKind.None) return;
        if (Targets.Contains(target)) Targets.Remove(target);
        else Targets.Add(target);
        Notify(nameof(TargetsText));
        _changed();
    }

    public PresetConfig ToConfig() => new()
    {
        Name = _name.Trim(),
        Percent = _percent,
        Hotkey = _hotkey,
        Enabled = _enabled,
        Knobs = Knobs.OrderBy(k => k).ToList(),
        Targets = Targets.Select(TargetEntry.From).ToList(),
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Edit<T>(ref T field, T value, params string[] names)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        foreach (string n in names) Notify(n);
        _changed();
    }

    private void Notify(string name)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (name == nameof(TargetsText)) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SwitchTip)));   // it names them too
    }
}
