using System.Windows;
using HouseStyle.Controls;

namespace MavcNg.App.Helpers;

/// <summary>Uses a thin bar as a countdown.</summary>
public static class CountdownBar
{
    /// <summary>Shows what is left, 1 to 0. Null hides the bar and keeps its room, so nothing around it moves.</summary>
    public static void ShowLeft(this Meter bar, double? left)
    {
        bar.Visibility = left is null ? Visibility.Hidden : Visibility.Visible;
        bar.Value = left ?? 0;
    }
}
