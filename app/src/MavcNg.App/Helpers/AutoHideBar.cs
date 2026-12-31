using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;

namespace MavcNg.App.Helpers;

/// <summary>
/// A scroll bar that shows itself when it appears and while the page scrolls, then fades out, as in a browser with
/// overlay scroll bars. It also shows while the mouse is on it, so it can still be grabbed. The app's scroll bar style sets On.
/// </summary>
public static class AutoHideBar
{
    private static readonly TimeSpan Stay = TimeSpan.FromMilliseconds(800);
    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(250);

    public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached(
        "On", typeof(bool), typeof(AutoHideBar), new PropertyMetadata(false, OnChanged));

    public static bool GetOn(DependencyObject d) => (bool)d.GetValue(OnProperty);

    public static void SetOn(DependencyObject d, bool value) => d.SetValue(OnProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollBar bar || e.NewValue is not true) return;
        bar.Opacity = 0;
        bar.ValueChanged += (_, _) => Show(bar);
        bar.IsVisibleChanged += (_, _) => { if (bar.IsVisible) Show(bar); };
        bar.MouseEnter += (_, _) => Show(bar);
        bar.MouseLeave += (_, _) => Show(bar);
    }

    /// <summary>On a ScrollViewer: the page it scrolls. Its bar then sits in the middle of the space between the content and the page's right edge.</summary>
    public static readonly DependencyProperty PageProperty = DependencyProperty.RegisterAttached(
        "Page", typeof(Border), typeof(AutoHideBar), new PropertyMetadata(null));

    public static Border? GetPage(DependencyObject d) => (Border?)d.GetValue(PageProperty);

    public static void SetPage(DependencyObject d, Border? value) => d.SetValue(PageProperty, value);

    /// <summary>
    /// Moves an upright bar to the middle of its page's padding. Measured, because the padding differs between the styles
    /// and some scroll areas reach into it. Only the picture moves, so the content keeps its width.
    /// </summary>
    private static void PutInTheMiddle(ScrollBar bar)
    {
        if (bar.Orientation != Orientation.Vertical || bar.TemplatedParent is not ScrollViewer viewer
            || GetPage(viewer) is not { } page || !page.IsAncestorOf(bar)) return;
        double moved = (bar.RenderTransform as TranslateTransform)?.X ?? 0;
        double middle = bar.TransformToAncestor(page).Transform(new Point(bar.ActualWidth / 2, 0)).X - moved;
        bar.RenderTransform = new TranslateTransform(page.ActualWidth - page.Padding.Right / 2 - middle, 0);
    }

    /// <summary>Shows the bar at once. It fades out again after a moment, unless the mouse is on it or drags it.</summary>
    private static void Show(ScrollBar bar)
    {
        PutInTheMiddle(bar);
        var show = new DoubleAnimationUsingKeyFrames { KeyFrames = { new DiscreteDoubleKeyFrame(1, TimeSpan.Zero) } };
        if (!bar.IsMouseOver && !bar.IsMouseCaptureWithin)
        {
            show.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, Stay));
            show.KeyFrames.Add(new LinearDoubleKeyFrame(0, Stay + Fade));
        }
        bar.BeginAnimation(UIElement.OpacityProperty, show);
    }
}
