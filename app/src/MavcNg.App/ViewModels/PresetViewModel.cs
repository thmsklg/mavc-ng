using System.Collections.ObjectModel;
using System.ComponentModel;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>One volume preset on the Presets page. Edits go straight to the owner, which marks the state as changed.</summary>
public sealed class PresetViewModel : INotifyPropertyChanged, ITargetHolder
{
    private readonly Action _changed;
    private string _name;
    private int _percent;
    private string _hotkey;
    private bool _fromKnobs;
    private bool _enabled = true;

    public PresetViewModel(PresetConfig config, ObservableCollection<KnobTarget> options, Action changed)
    {
        _changed = changed;
        Options = options;
        _name = config.Name;
        _percent = Math.Clamp(config.Percent, 0, 100);
        _hotkey = config.Hotkey;
        _fromKnobs = config.FromKnobs;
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

    public string Name
    {
        get => _name;
        set => Edit(ref _name, value, nameof(Name));
    }

    public int Percent
    {
        get => _percent;
        set => Edit(ref _percent, Math.Clamp(value, 0, 100), nameof(Percent));
    }

    /// <summary>The hotkey, such as Ctrl+Alt+B. Empty when none is set.</summary>
    public string Hotkey
    {
        get => _hotkey;
        set => Edit(ref _hotkey, value, nameof(Hotkey), nameof(HotkeyText));
    }

    private bool _navSelected;

    /// <summary>True for the preset shown on the presets page. Only the navigation style reads it.</summary>
    public bool IsNavSelected { get => _navSelected; set { _navSelected = value; Notify(nameof(IsNavSelected)); } }

    public bool Enabled
    {
        get => _enabled;
        set => Edit(ref _enabled, value, nameof(Enabled));
    }

    public bool FromKnobs
    {
        get => _fromKnobs;
        set => Edit(ref _fromKnobs, value, nameof(FromKnobs));
    }

    public string HotkeyText => string.IsNullOrEmpty(_hotkey) ? "Click, then press a key combination" : _hotkey;

    /// <summary>The targets as one line, for the card.</summary>
    public string TargetsText => Targets.Count == 0 ? "No targets chosen" : string.Join(", ", Targets.Select(t => t.ToString()));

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
        FromKnobs = _fromKnobs,
        Enabled = _enabled,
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

    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
