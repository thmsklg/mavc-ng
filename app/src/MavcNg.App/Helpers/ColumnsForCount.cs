using System.Globalization;
using System.Windows.Data;

namespace MavcNg.App.Helpers;

/// <summary>How many bubbles share a line in the rows layout: one target takes the whole line, more than one go two to a line.</summary>
public sealed class ColumnsForCount : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is int count && count >= 2 ? 2 : 1;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
