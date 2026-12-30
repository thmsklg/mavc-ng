using System.Windows;
using System.Windows.Media.Animation;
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
