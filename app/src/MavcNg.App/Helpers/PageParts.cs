using System.Windows;
using System.Windows.Controls;

namespace MavcNg.App.Helpers;

/// <summary>
/// The one layout of a page made of parts: a menu, then the page beside it, with a line between them.
/// The line's thickness comes from its style (PartLine or PartLineAcross); an upright one is level with the menu's first entry.
/// Presets, Settings and Calibrate all use it, so their menus and titles sit in the same place.
/// </summary>
public static class PageParts
{
    /// <summary>Room round the page. It belongs to the parts, so the lines can come closer to the edges than they do.</summary>
    private const double Edge = 12;
    private const double LineWidth = 1;
    private const double MenuWidth = 158;

    /// <summary>Room a menu leaves round its entries, for the ring that shows where the keyboard is.</summary>
    public static readonly Thickness MenuRoom = new(4);

    /// <summary>Puts part, line, part… side by side, or one below the other when stacked. The first part is the menu.</summary>
    public static void Arrange(bool stacked, params Border[] parts)
    {
        int last = parts.Length - 1;
        parts[0].Width = stacked ? double.NaN : MenuWidth;
        for (int i = 0; i <= last; i++)
        {
            Grid.SetRow(parts[i], stacked ? i : 0);
            Grid.SetColumn(parts[i], stacked ? 0 : i);
            Grid.SetRowSpan(parts[i], stacked ? 1 : parts.Length);
            Grid.SetColumnSpan(parts[i], stacked ? parts.Length : 1);

            bool line = i % 2 == 1;
            if (line)
            {
                parts[i].SetResourceReference(FrameworkElement.StyleProperty, stacked ? "PartLineAcross" : "PartLine");
                if (stacked) parts[i].ClearValue(FrameworkElement.MarginProperty);
                else parts[i].Margin = new Thickness(0, Edge + parts[0].Padding.Top + MenuRoom.Top, 0, Edge + parts[0].Padding.Bottom + MenuRoom.Bottom);
                continue;
            }
            double before = i == 0 ? Edge : 0, after = i == last ? Edge : Edge - LineWidth;
            parts[i].Margin = stacked ? new Thickness(Edge, before, Edge, after) : new Thickness(before, Edge, after, Edge);
        }
    }
}
