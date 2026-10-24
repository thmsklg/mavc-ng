using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>
/// Width for the row of knob cards: the visible width when the cards fit, otherwise enough for every card at its
/// smallest, so the row scrolls sideways instead of squeezing cards until their text is cut off.
/// Values: the visible width and the number of cards. Parameter: "smallest card width,space kept free after the
/// cards", for example "160,48".
/// </summary>
public sealed class FillOrMinimumWidth : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        double visible = values.Length > 0 && values[0] is double v && !double.IsNaN(v) ? v : 0;
        int count = values.Length > 1 && values[1] is int c ? c : 0;
        string[] parts = (parameter as string ?? "160").Split(',');
        double perCard = Number(parts[0], 160);
        double reserved = parts.Length > 1 ? Number(parts[1], 0) : 0;
        return Math.Max(visible - reserved, count * perCard);
    }

    private static double Number(string text, double fallback) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : fallback;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
