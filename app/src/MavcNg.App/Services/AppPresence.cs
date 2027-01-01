using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MavcNg.Core.Knobs;

namespace MavcNg.App;

/// <summary>
/// Which apps are running right now, by process name. Refreshed every few seconds from the audio sessions:
/// an app that closes loses its session and turns grey in its target bubble.
/// </summary>
public static class AppPresence
{
    public static HashSet<string> Running { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The recording devices plugged in right now, by name.</summary>
    public static HashSet<string> Microphones { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>An app is "running" while it has an audio session; a named microphone while it is plugged in.</summary>
    public static bool IsRunning(KnobTarget target) => target.Kind switch
    {
        TargetKind.Application => Running.Contains(target.Name),
        TargetKind.Microphone when target.Name.Length > 0 => Microphones.Contains(target.Name),
        _ => true,
    };
}

/// <summary>The name to show for a program, in lists that hold program names.</summary>
public sealed class AppNameConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is string program ? AppNames.Of(program) : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// How a target's bubble shows whether it is running: an accent edge and normal text, or a grey edge and grey text.
/// Not running is normal (a game that is closed), so it is quiet, not red. The parameter picks the part:
/// "edge" (the default), "text", "name" for the label, or "tip" for the tooltip. Refreshed with the presence table.
/// </summary>
public sealed class PresenceBrushConverter : IMultiValueConverter
{
    public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        bool running = values.Length > 0 && values[0] is KnobTarget target && AppPresence.IsRunning(target);
        if (parameter as string == "name") return values.FirstOrDefault()?.ToString();
        if (parameter as string == "tip")
            return running ? null : "Not running or not connected right now. The knob takes over as soon as it is.";
        string brush = parameter as string == "text" ? (running ? "BrushText" : "BrushMuted") : running ? "BrushAccent" : "BrushEdge";
        return System.Windows.Application.Current.Resources[brush] as System.Windows.Media.Brush ?? System.Windows.Media.Brushes.Gray;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
