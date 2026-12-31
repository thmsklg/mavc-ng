using System.Globalization;

namespace MavcNg.Core;

/// <summary>The one order of names in the menus: A to Z, and by number where there is one, so COM3 comes before COM10.</summary>
public static class MenuOrder
{
    public static StringComparer Names { get; } =
        StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
}
