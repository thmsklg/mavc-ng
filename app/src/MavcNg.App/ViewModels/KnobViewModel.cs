using System.ComponentModel;
using System.Runtime.CompilerServices;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.App.ViewModels;

/// <summary>UI state for one knob card.</summary>
public sealed class KnobViewModel : INotifyPropertyChanged
{
    private int _raw;
    private bool _reverse;
    private KnobTarget _selectedTarget = KnobTarget.None;

    public KnobViewModel(int index, KnobSettings settings)
    {
        Index = index;
        _reverse = settings.Reverse;
        _selectedTarget = settings.Target;
    }

    public int Index { get; }

    public string Title => $"Knob {Index + 1}";

    public int Raw
    {
        get => _raw;
        set
        {
            if (_raw == value) return;
            _raw = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RawText));
        }
    }

    public string RawText => $"{Raw}%";

    public bool Reverse
    {
        get => _reverse;
        set => SetField(ref _reverse, value);
    }

    /// <summary>Selected audio target. Compared by value, so the ComboBox keeps its selection after a refresh.</summary>
    public KnobTarget SelectedTarget
    {
        get => _selectedTarget;
        set => SetField(ref _selectedTarget, value ?? KnobTarget.None);
    }

    public void ApplyTo(KnobSettings settings)
    {
        settings.Reverse = Reverse;
        settings.SetTarget(SelectedTarget);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        OnPropertyChanged(name);
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
