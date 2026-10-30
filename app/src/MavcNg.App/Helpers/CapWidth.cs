using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>
/// A width that is at most the parameter but never more than the room there is, so a field keeps its usual size on a
/// wide page and shrinks on a narrow one. Parameter "260" or "260,100": the usual width, and room to leave for
/// something beside the field (such as a Delete button). Never below 80 px.
/// </summary>
public sealed class CapWidth : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double room = value is double w && !double.IsNaN(w) && w > 0 ? w : double.PositiveInfinity;
        string[] parts = (parameter as string ?? "260").Split(',');
        double cap = double.Parse(parts[0], CultureInfo.InvariantCulture);
        double leave = parts.Length > 1 ? double.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        return Math.Max(80, Math.Min(cap, room - leave));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
