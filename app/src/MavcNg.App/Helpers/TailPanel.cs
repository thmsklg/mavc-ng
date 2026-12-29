using System.Windows;
using System.Windows.Controls;

// Explicit names: WinForms is imported implicitly, and these names exist in both libraries.
using Panel = System.Windows.Controls.Panel;
using Size = System.Windows.Size;

namespace MavcNg.App.Helpers;

/// <summary>
/// Two children: a list that wraps, and a small button that belongs to it (a knob's targets and their "+").
/// The button sits right behind the list, and always keeps its room: the list wraps earlier instead of pushing it out.
/// </summary>
public sealed class TailPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2) return default;
        UIElement list = InternalChildren[0], tail = InternalChildren[1];
        tail.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        list.Measure(new Size(Math.Max(0, availableSize.Width - tail.DesiredSize.Width), double.PositiveInfinity));
        return new Size(list.DesiredSize.Width + tail.DesiredSize.Width, Math.Max(list.DesiredSize.Height, tail.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (InternalChildren.Count != 2) return finalSize;
        UIElement list = InternalChildren[0], tail = InternalChildren[1];
        double width = Math.Min(list.DesiredSize.Width, Math.Max(0, finalSize.Width - tail.DesiredSize.Width));
        // Both start at the top of the same line; the pair is centred when there is height to spare.
        double height = Math.Max(list.DesiredSize.Height, tail.DesiredSize.Height);
        double top = Math.Max(0, (finalSize.Height - height) / 2);
        list.Arrange(new Rect(0, top, width, list.DesiredSize.Height));
        tail.Arrange(new Rect(width, top, tail.DesiredSize.Width, tail.DesiredSize.Height));
        return finalSize;
    }
}
