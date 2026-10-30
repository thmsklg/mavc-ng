using System.Windows;
using System.Windows.Controls;

// Explicit names: WinForms is imported implicitly, and these names exist in both libraries.
using Panel = System.Windows.Controls.Panel;
using Size = System.Windows.Size;

namespace MavcNg.App.Helpers;

/// <summary>
/// Stacks its children and shares any spare height between them, so the rows fill the window.
/// When there is not enough height the rows keep the height they need and the panel reports the total,
/// so a scroll viewer around it scrolls instead of squeezing them.
/// </summary>
public sealed class FillPanel : Panel
{
    public static readonly DependencyProperty MaxExtraProperty =
        DependencyProperty.Register(nameof(MaxExtra), typeof(double), typeof(FillPanel),
            new FrameworkPropertyMetadata(double.PositiveInfinity, FrameworkPropertyMetadataOptions.AffectsArrange));

    /// <summary>The most height one row may gain from the spare height. 0 keeps every row at the height it needs.</summary>
    public double MaxExtra
    {
        get => (double)GetValue(MaxExtraProperty);
        set => SetValue(MaxExtraProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = 0, height = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            width = Math.Max(width, child.DesiredSize.Width);
            height += child.DesiredSize.Height;
        }
        return new Size(double.IsInfinity(availableSize.Width) ? width : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int count = InternalChildren.Count;
        if (count == 0) return finalSize;

        double needed = InternalChildren.Cast<UIElement>().Sum(c => c.DesiredSize.Height);
        double extra = Math.Min(MaxExtra, Math.Max(0, finalSize.Height - needed) / count);

        double top = 0;
        foreach (UIElement child in InternalChildren)
        {
            double height = child.DesiredSize.Height + extra;
            child.Arrange(new Rect(0, top, finalSize.Width, height));
            top += height;
        }
        // Always the size it was given (or more): a smaller answer would make the rows float to the middle of the window.
        return new Size(finalSize.Width, Math.Max(finalSize.Height, needed));
    }
}
