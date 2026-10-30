using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>
/// The width of one knob's targets column in the rows layout: one 176 px slot per target, but never more slots
/// than fit side by side in the window. Each knob gets its own width, so adding a target moves only that knob's
/// Add target button; the targets that do not fit wrap below and make that card taller.
/// </summary>
public sealed class TargetsWidth : IMultiValueConverter
{
    /// <summary>One target: the 170 px bubble and a 6 px gap.</summary>
    public const double SlotWidth = 176;

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        int count = values.Length > 0 && values[0] is int c ? c : 1;
        int perLine = values.Length > 1 && values[1] is int p ? p : 1;
        return Math.Min(Math.Max(count, 1), Math.Max(perLine, 1)) * SlotWidth;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
