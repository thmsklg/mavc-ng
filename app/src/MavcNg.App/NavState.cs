using System.Windows;

namespace MavcNg.App;

/// <summary>
/// Whether a navigation item is the one being shown. The shared navigation style fills it with the
/// lighter grey while it is true. Used by the settings sections and the presets list alike.
/// A sidebar button also has the shortcut that does the same, for its tooltip.
/// </summary>
public static class NavState
{
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.RegisterAttached(
        "IsSelected", typeof(bool), typeof(NavState), new PropertyMetadata(false));

    public static bool GetIsSelected(DependencyObject d) => (bool)d.GetValue(IsSelectedProperty);

    public static void SetIsSelected(DependencyObject d, bool value) => d.SetValue(IsSelectedProperty, value);

    public static readonly DependencyProperty ShortcutProperty = DependencyProperty.RegisterAttached(
        "Shortcut", typeof(string), typeof(NavState), new PropertyMetadata(null));

    public static string? GetShortcut(DependencyObject d) => (string?)d.GetValue(ShortcutProperty);

    public static void SetShortcut(DependencyObject d, string? value) => d.SetValue(ShortcutProperty, value);
}
