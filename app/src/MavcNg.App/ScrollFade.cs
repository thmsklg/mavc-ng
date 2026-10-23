using System.Windows;
using System.Windows.Controls;

namespace MavcNg.App;

/// <summary>
/// Fades at the top and bottom of a scroll area that show only where there is more to scroll. At the very top
/// the top fade is gone, at the very bottom the bottom fade is gone, and in between each one grows over the first
/// pixels of scrolling. Set ScrollFade.Top and ScrollFade.Bottom on a ScrollViewer to the two fade elements.
/// </summary>
public static class ScrollFade
{
    /// <summary>Pixels of scrolling over which a fade goes from nothing to full.</summary>
    private const double Ramp = 24;

    public static readonly DependencyProperty TopProperty = DependencyProperty.RegisterAttached(
        "Top", typeof(UIElement), typeof(ScrollFade), new PropertyMetadata(null, OnFadeChanged));

    public static readonly DependencyProperty BottomProperty = DependencyProperty.RegisterAttached(
        "Bottom", typeof(UIElement), typeof(ScrollFade), new PropertyMetadata(null, OnFadeChanged));

    private static readonly DependencyProperty HookedProperty = DependencyProperty.RegisterAttached(
        "Hooked", typeof(bool), typeof(ScrollFade), new PropertyMetadata(false));

    public static UIElement? GetTop(DependencyObject d) => (UIElement?)d.GetValue(TopProperty);
    public static void SetTop(DependencyObject d, UIElement? value) => d.SetValue(TopProperty, value);
    public static UIElement? GetBottom(DependencyObject d) => (UIElement?)d.GetValue(BottomProperty);
    public static void SetBottom(DependencyObject d, UIElement? value) => d.SetValue(BottomProperty, value);

    private static void OnFadeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer) return;
        if (!(bool)viewer.GetValue(HookedProperty))
        {
            viewer.SetValue(HookedProperty, true);
            // ScrollChanged also fires when the content or the window changes size, so a page that stops
            // needing to scroll loses its fades too.
            viewer.ScrollChanged += (_, _) => Update(viewer);
            viewer.Loaded += (_, _) => Update(viewer);
        }
        Update(viewer);
    }

    private static void Update(ScrollViewer viewer)
    {
        if (GetTop(viewer) is { } top)
            top.Opacity = Math.Clamp(viewer.VerticalOffset / Ramp, 0, 1);
        if (GetBottom(viewer) is { } bottom)
            bottom.Opacity = Math.Clamp((viewer.ScrollableHeight - viewer.VerticalOffset) / Ramp, 0, 1);
    }
}
