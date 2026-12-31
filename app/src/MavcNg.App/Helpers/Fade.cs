using System.Windows;
using System.Windows.Media.Animation;

namespace MavcNg.App.Helpers;

/// <summary>
/// Fades a part in while <c>Shown</c> is true and out again after, instead of switching it on and off. For parts that come and go
/// with the mouse. Its place stays free, so nothing moves.
/// </summary>
public static class Fade
{
    private static readonly Duration Time = TimeSpan.FromSeconds(0.14);   // as long as a button takes to come back up

    public static readonly DependencyProperty ShownProperty = DependencyProperty.RegisterAttached(
        "Shown", typeof(bool), typeof(Fade), new PropertyMetadata(true, OnChanged));

    public static bool GetShown(DependencyObject d) => (bool)d.GetValue(ShownProperty);

    public static void SetShown(DependencyObject d, bool value) => d.SetValue(ShownProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement part) return;
        // Nothing to fade before it is on the screen, or when Windows is set to show no animations
        bool animate = part.IsLoaded && SystemParameters.ClientAreaAnimation;
        part.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(e.NewValue is true ? 1 : 0, animate ? Time : TimeSpan.Zero));
    }
}
