using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>
/// Width for the row of knob cards: the visible width when the cards fit, otherwise enough for every card at its
/// smallest, so the row scrolls sideways instead of squeezing cards until their text is cut off.
/// Values: the visible width and the number of cards. Parameter: the smallest width of one card.
/// </summary>
public sealed class FillOrMinimumWidth : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        double visible = values.Length > 0 && values[0] is double v && !double.IsNaN(v) ? v : 0;
        int count = values.Length > 1 && values[1] is int c ? c : 0;
        double perCard = double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out double p) ? p : 160;
        return Math.Max(visible, count * perCard);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
