using System.Windows;

namespace MavcNg.App;

/// <summary>
/// Whether a navigation item is the one being shown. The shared navigation style draws the green
/// selection border while it is true. Used by the settings sections and the presets list alike.
/// </summary>
public static class NavState
{
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.RegisterAttached(
        "IsSelected", typeof(bool), typeof(NavState), new PropertyMetadata(false));

    public static bool GetIsSelected(DependencyObject d) => (bool)d.GetValue(IsSelectedProperty);

    public static void SetIsSelected(DependencyObject d, bool value) => d.SetValue(IsSelectedProperty, value);
}
