using System.ComponentModel;
using HouseStyle.Themes;

namespace MavcNg.App.ViewModels;

/// <summary>A part of the style in the settings, such as Corners, with its options side by side.</summary>
public sealed class StylePartViewModel
{
    public StylePartViewModel(ThemeStyles.Part part, Func<string> current, Action<string> choose)
    {
        Name = part.Name;
        DisplayName = part.DisplayName;
        Options = part.Options.Select(o => new StyleOptionViewModel(o, current, choose)).ToList();
    }

    public string Name { get; }

    public string DisplayName { get; }

    public IReadOnlyList<StyleOptionViewModel> Options { get; }

    /// <summary>Marks the option in use again, after the style changed.</summary>
    public void Refresh()
    {
        foreach (StyleOptionViewModel option in Options) option.Refresh();
    }
}

/// <summary>One option of a part. Setting IsChosen to true picks it; the others follow.</summary>
public sealed class StyleOptionViewModel(ThemeStyles.Option option, Func<string> current, Action<string> choose) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string DisplayName => option.DisplayName;

    public bool IsChosen
    {
        get => current() == option.Name;
        set
        {
            if (value && !IsChosen) choose(option.Name);
        }
    }

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChosen)));
}
