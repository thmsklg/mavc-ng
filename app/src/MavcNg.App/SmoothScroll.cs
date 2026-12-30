using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MavcNg.App;

/// <summary>
/// Smooth but quick mouse-wheel scrolling for every scroll area in the app. Each notch moves the target position,
/// and the view glides there in about 150 ms. Turning the wheel faster adds up, so it never feels laggy.
/// Lists that scroll by whole items keep WPF's own scrolling.
/// </summary>
public static class SmoothScroll
{
    private const double PixelsPerNotch = 60;
    private const double Catchup = 0.35;   // share of the remaining distance covered each frame

    /// <summary>A wheel turn within this time of the last scroll belongs to the same scroll.</summary>
    private const long SameScrollMs = 400;

    private static readonly Dictionary<ScrollViewer, double> Targets = new();
    private static long _lastScroll = -SameScrollMs;

    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnWheel));

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ScrollViewer viewer) return;
        bool scrolling = Environment.TickCount64 - _lastScroll < SameScrollMs;
        if (SliderTakes(e.OriginalSource as DependencyObject))
        {
            if (!scrolling) return;   // the slider moves, the page stays
            e.Handled = true;         // the slider only came under the mouse while scrolling, so it stays, also at the end of the page
            _lastScroll = Environment.TickCount64;
            if (Innermost(e.OriginalSource as DependencyObject, e.Delta) is { CanContentScroll: false } page) Glide(page, e.Delta);
            return;
        }
        // Only the innermost area under the mouse that can still move this way scrolls.
        if (!ReferenceEquals(Innermost(e.OriginalSource as DependencyObject, e.Delta), viewer)) return;
        if (viewer.CanContentScroll) return;   // item-by-item lists: leave them to WPF

        e.Handled = true;
        _lastScroll = Environment.TickCount64;
        Glide(viewer, e.Delta);
    }

    /// <summary>Whether the wheel moves a slider here. The slider of a setting (ValueSlider) leaves the wheel to the page.</summary>
    private static bool SliderTakes(DependencyObject? source)
    {
        for (DependencyObject? d = source; d is Visual; d = VisualTreeHelper.GetParent(d))
            if (d is ValueSlider) return false;
        return HouseStyle.Controls.SliderWheel.Takes(source);
    }

    private static void Glide(ScrollViewer viewer, int delta)
    {
        double from = Targets.TryGetValue(viewer, out double t) ? t : viewer.VerticalOffset;
        double to = Math.Clamp(from - delta / 120.0 * PixelsPerNotch, 0, viewer.ScrollableHeight);
        bool running = Targets.Count > 0;
        Targets[viewer] = to;
        if (!running) CompositionTarget.Rendering += Step;
    }

    private static ScrollViewer? Innermost(DependencyObject? start, int delta)
    {
        for (DependencyObject? d = start; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            if (d is ScrollViewer sv && sv.ScrollableHeight > 0
                && (delta > 0 ? sv.VerticalOffset > 0 : sv.VerticalOffset < sv.ScrollableHeight))
                return sv;
        }
        return null;
    }

    private static void Step(object? sender, EventArgs e)
    {
        foreach (var (viewer, target) in Targets.ToList())
        {
            double now = viewer.VerticalOffset;
            double gap = target - now;
            if (Math.Abs(gap) < 0.5 || !viewer.IsVisible)
            {
                viewer.ScrollToVerticalOffset(target);
                Targets.Remove(viewer);
                continue;
            }
            viewer.ScrollToVerticalOffset(now + gap * Catchup);
        }
        if (Targets.Count == 0) CompositionTarget.Rendering -= Step;
    }
}
