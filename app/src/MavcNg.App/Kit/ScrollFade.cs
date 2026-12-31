using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace HouseStyle.Controls;

/// <summary>
/// A scrolling area never cuts its content off hard: it fades out over 12 px at the top and the bottom, only where there is
/// more. Set <c>ScrollFade.Colour</c> on a ScrollViewer to the brush behind it, as DynamicResource: BrushPage on a page,
/// BrushSurface on a side panel, BrushRaised on a card. The fade is painted in that colour over the content, not made with
/// an OpacityMask, so the text stays sharp.
/// </summary>
public static class ScrollFade
{
    private const double FadeSize = 12;

    public static readonly DependencyProperty ColourProperty = DependencyProperty.RegisterAttached(
        "Colour", typeof(Brush), typeof(ScrollFade), new PropertyMetadata(null, OnColourChanged));

    public static Brush? GetColour(DependencyObject viewer) => (Brush?)viewer.GetValue(ColourProperty);

    public static void SetColour(DependencyObject viewer, Brush? value) => viewer.SetValue(ColourProperty, value);

    private static readonly DependencyProperty FadeProperty = DependencyProperty.RegisterAttached(
        "Fade", typeof(Fade), typeof(ScrollFade));

    private static void OnColourChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer) return;
        if (e.OldValue is null)
        {
            viewer.Loaded += (_, _) => Attach(viewer);
            // also sent when the content or the window changes its size
            viewer.ScrollChanged += (_, _) => Attach(viewer);
        }
        (viewer.GetValue(FadeProperty) as Fade)?.InvalidateVisual();
    }

    /// <summary>Puts the fade on the content, in the layer inside the scrolling area, so it never covers anything else.</summary>
    private static void Attach(ScrollViewer viewer)
    {
        var fade = viewer.GetValue(FadeProperty) as Fade;
        if (viewer.Content is UIElement content && fade?.AdornedElement != content && AdornerLayer.GetAdornerLayer(content) is { } layer)
        {
            if (fade != null) (VisualTreeHelper.GetParent(fade) as AdornerLayer)?.Remove(fade);
            fade = new Fade(content, viewer);
            layer.Add(fade);
            viewer.SetValue(FadeProperty, fade);
        }
        fade?.InvalidateVisual();
    }

    private sealed class Fade : Adorner
    {
        private readonly ScrollViewer _viewer;

        public Fade(UIElement content, ScrollViewer viewer) : base(content)
        {
            _viewer = viewer;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext drawing)
        {
            if (GetColour(_viewer) is not SolidColorBrush { Color: var colour } || VisualTreeHelper.GetParent(this) is not AdornerLayer layer) return;
            // a ListBox counts what it scrolls in rows, not in pixels: one hidden row is the whole fade
            double unit = _viewer.CanContentScroll ? FadeSize : 1;
            double top = Math.Min(FadeSize, _viewer.VerticalOffset * unit);
            double end = Math.Min(FadeSize, (_viewer.ScrollableHeight - _viewer.VerticalOffset) * unit);
            // the layer is as big as the part you see; this adorner moves with the content
            Point corner = layer.TranslatePoint(new Point(), AdornedElement);
            Color clear = Color.FromArgb(0, colour.R, colour.G, colour.B);
            if (top > 0) drawing.DrawRectangle(new LinearGradientBrush(colour, clear, 90), null, new Rect(corner, new Size(layer.ActualWidth, top)));
            if (end > 0) drawing.DrawRectangle(new LinearGradientBrush(clear, colour, 90), null, new Rect(new Point(corner.X, corner.Y + layer.ActualHeight - end), new Size(layer.ActualWidth, end)));
        }
    }
}
