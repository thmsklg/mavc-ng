using System.ComponentModel;

namespace MavcNg.App;

/// <summary>One item of a settings side menu. IsSelected draws the green border.</summary>
public sealed class NavItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public NavItem(string tag, string label)
    {
        Tag = tag;
        Label = label;
    }

    public string Tag { get; }

    public string Label { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
