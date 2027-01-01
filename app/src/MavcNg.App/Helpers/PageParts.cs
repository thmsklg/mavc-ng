using System.Windows;
using System.Windows.Controls;

namespace MavcNg.App.Helpers;

/// <summary>
/// The one layout of a page made of parts: a menu, then the page beside it, with a line between them.
/// The lines come from their style (PartLine or PartLineAcross), the space round a page from CardPadding.
/// Presets, Settings and Calibrate all use it, so their menus and titles sit in the same place.
/// </summary>
public static class PageParts
{
    /// <summary>From a menu's entries to the edges of their panel and to the line beside them.</summary>
    private const double MenuGap = 8;
    private const double MenuWidth = 150;

    /// <summary>Room a scrolling area leaves round its content, for the ring that shows where the keyboard is. It is part of the space above.</summary>
    public const double RingRoom = 4;

    /// <summary>The ring's room round the entries of a menu.</summary>
    public static readonly Thickness MenuRoom = new(RingRoom);

    /// <summary>The free space beside parts that scroll together: as little as beside the menu, which reaches closest to the edge.</summary>
    public static readonly Thickness StackedSpace = new(MenuGap);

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

            if (i == 0)
            {
                parts[i].Margin = new Thickness(MenuGap - RingRoom);
                AutoHideBar.SetSpace(parts[i], MenuRoom);
            }
            else if (i % 2 == 1) parts[i].SetResourceReference(FrameworkElement.StyleProperty, stacked ? "PartLineAcross" : "PartLine");
            else
            {
                parts[i].SetResourceReference(Border.PaddingProperty, "CardPadding");
                parts[i].SetResourceReference(AutoHideBar.SpaceProperty, "CardPadding");
            }
        }
    }
}
