using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>
/// The tooltip of a sidebar button: its name and shortcut while only the icon shows, just the shortcut when the name
/// stands beside it, and none when that leaves nothing to say. Values: the name, the shortcut, whether the sidebar is expanded.
/// </summary>
public sealed class SideTip : IMultiValueConverter
{
    public static SideTip Instance { get; } = new();

    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        string? name = values[0] as string, shortcut = values[1] as string;
        if (values[2] is true) return shortcut;
        return shortcut is null ? name : $"{name} ({shortcut})";
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
