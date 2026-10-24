using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>
/// How many columns of at least the given width (the parameter, for example "150") fit into a width.
/// The target bubbles in the rows layout share each line evenly this way, so no gap is left at the end of a line.
/// </summary>
public sealed class ColumnsForWidth : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double width = value is double w && !double.IsNaN(w) ? w : 0;
        double min = double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out double m) ? m : 150;
        return Math.Max(1, (int)(width / min));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
