using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Orientation = System.Windows.Controls.Orientation;
using Point = System.Windows.Point;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;
using TextBoxBase = System.Windows.Controls.Primitives.TextBoxBase;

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
        // After every layout, because the bar's place is only right then. Not before it is loaded, or the layout would keep it alive.
        void Place(object? sender, EventArgs e) => PutInTheMiddle(bar);
        bar.Loaded += (_, _) => { bar.LayoutUpdated -= Place; bar.LayoutUpdated += Place; };
        bar.Unloaded += (_, _) => bar.LayoutUpdated -= Place;
    }

    /// <summary>
    /// On the Border round a page or a menu: the free space between its content and its edge. Every upright bar inside then sits
    /// in the middle of that space, without anything set on its ScrollViewer. Only the right side counts.
    /// </summary>
    public static readonly DependencyProperty SpaceProperty = DependencyProperty.RegisterAttached(
        "Space", typeof(Thickness?), typeof(AutoHideBar), new PropertyMetadata(null));

    public static Thickness? GetSpace(DependencyObject d) => (Thickness?)d.GetValue(SpaceProperty);

    public static void SetSpace(DependencyObject d, Thickness? value) => d.SetValue(SpaceProperty, value);

    /// <summary>
    /// Moves an upright bar to the middle of the space at the edge of its page. Measured, because some scroll areas reach into
    /// that space. Only the picture moves, so the content keeps its width.
    /// </summary>
    private static void PutInTheMiddle(ScrollBar bar)
    {
        if (!bar.IsVisible || bar.Orientation != Orientation.Vertical || PageOf(bar) is not { } page) return;
        if (bar.RenderTransform is not TranslateTransform { IsFrozen: false } move) bar.RenderTransform = move = new TranslateTransform();
        double middle = bar.TransformToAncestor(page).Transform(new Point(bar.ActualWidth / 2, 0)).X - move.X;
        double x = page.ActualWidth - GetSpace(page)!.Value.Right / 2 - middle;
        if (Math.Abs(x - move.X) > 0.1) move.X = x;
    }

    /// <summary>The page a bar scrolls. None for a text box, whose bar belongs in the box, and for a menu that popped up.</summary>
    private static Border? PageOf(ScrollBar bar)
    {
        for (DependencyObject? part = VisualTreeHelper.GetParent(bar); part is not null and not TextBoxBase; part = VisualTreeHelper.GetParent(part))
            if (part is Border page && GetSpace(page) is not null) return page;
        return null;
    }

    /// <summary>Shows the bar at once. It fades out again after a moment, unless the mouse is on it or drags it.</summary>
    private static void Show(ScrollBar bar)
    {
        var show = new DoubleAnimationUsingKeyFrames { KeyFrames = { new DiscreteDoubleKeyFrame(1, TimeSpan.Zero) } };
        if (!bar.IsMouseOver && !bar.IsMouseCaptureWithin)
        {
            show.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, Stay));
            show.KeyFrames.Add(new LinearDoubleKeyFrame(0, Stay + Fade));
        }
        bar.BeginAnimation(UIElement.OpacityProperty, show);
    }
}
