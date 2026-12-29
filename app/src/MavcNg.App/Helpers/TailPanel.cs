using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Explicit names: WinForms is imported implicitly, and these names exist in both libraries.
using ItemsControl = System.Windows.Controls.ItemsControl;
using Panel = System.Windows.Controls.Panel;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MavcNg.App.Helpers;

/// <summary>
/// Two children: a list that wraps, and a small button that belongs to it (a knob's targets and their "+").
/// The button sits right behind the last item, on its line, and always keeps its room: the list wraps earlier
/// instead of pushing it out.
/// </summary>
public sealed class TailPanel : Panel
{
    protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
    {
        base.OnVisualChildrenChanged(visualAdded, visualRemoved);
        // A changed list can keep its size (a target on the last line goes), and the button still has to move.
        if (visualAdded is ItemsControl added) ((INotifyCollectionChanged)added.Items).CollectionChanged += ItemsChanged;
        if (visualRemoved is ItemsControl removed) ((INotifyCollectionChanged)removed.Items).CollectionChanged -= ItemsChanged;
    }

    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateMeasure();

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2) return default;
        UIElement list = InternalChildren[0], tail = InternalChildren[1];
        tail.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        list.Measure(new Size(Math.Max(0, availableSize.Width - tail.DesiredSize.Width), double.PositiveInfinity));
        // No wider than it has to be: a short last line leaves room for the button under the longer lines above it.
        double width = Math.Max(list.DesiredSize.Width, LastItemEnd(list).X + tail.DesiredSize.Width);
        return new Size(width, Math.Max(list.DesiredSize.Height, tail.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (InternalChildren.Count != 2) return finalSize;
        UIElement list = InternalChildren[0], tail = InternalChildren[1];
        // The pair is centred when there is height to spare.
        double height = Math.Max(list.DesiredSize.Height, tail.DesiredSize.Height);
        double top = Math.Max(0, (finalSize.Height - height) / 2);
        list.Arrange(new Rect(0, top, list.DesiredSize.Width, list.DesiredSize.Height));
        Point end = LastItemEnd(list);
        tail.Arrange(new Rect(end.X, top + end.Y, tail.DesiredSize.Width, tail.DesiredSize.Height));
        return finalSize;
    }

    /// <summary>The right edge of the list's last item and the top of its line, worked out as the WrapPanel does it.</summary>
    private static Point LastItemEnd(UIElement list)
    {
        if (FindWrapPanel(list) is not { } panel) return new Point(list.DesiredSize.Width, 0);
        double x = 0, y = 0, line = 0, width = panel.DesiredSize.Width;
        foreach (UIElement item in panel.Children)
        {
            Size size = item.DesiredSize;
            if (x > 0 && x + size.Width > width + 0.5)
            {
                y += line;
                x = line = 0;
            }
            x += size.Width;
            line = Math.Max(line, size.Height);
        }
        return new Point(x, y);
    }

    private static WrapPanel? FindWrapPanel(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if ((child as WrapPanel ?? FindWrapPanel(child)) is { } found) return found;
        }
        return null;
    }
}
