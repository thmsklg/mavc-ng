using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MavcNg.Core.Knobs;

namespace MavcNg.App;

/// <summary>
/// Which apps are running right now, by process name. Refreshed every few seconds from the audio sessions:
/// an app that closes loses its session and turns red in its target bubble.
/// </summary>
public static class AppPresence
{
    public static HashSet<string> Running { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsRunning(KnobTarget target) =>
        target.Kind != TargetKind.Application || Running.Contains(target.Name);
}

/// <summary>Green for a target that is running, red for an app that is not. Refreshed with the presence table.</summary>
public sealed class PresenceBrushConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        bool running = values.Length > 0 && values[0] is KnobTarget target && AppPresence.IsRunning(target);
        return System.Windows.Application.Current.Resources[running ? "BrushAccent" : "BrushDanger"] as System.Windows.Media.Brush ?? System.Windows.Media.Brushes.Gray;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
