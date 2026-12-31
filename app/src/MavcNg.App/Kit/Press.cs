using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Point = System.Windows.Point;

namespace HouseStyle.Themes;

/// <summary>
/// A button gets a little smaller while it is pressed, quickly in and gently back. The button template in Theme.xaml sets
/// both properties on the part that is drawn; a button style sets <c>Size</c> on the button (an icon shrinks a little more; 1
/// keeps it still, for a dropdown).
/// </summary>
public static class Press
{
    private const double Edge = 2.5;   // no edge moves in by more than this, so a wide button shrinks less

    private static readonly Duration In = TimeSpan.FromSeconds(0.05);
    private static readonly Duration Out = TimeSpan.FromSeconds(0.14);

    /// <summary>How big it is while pressed: 1 is full size.</summary>
    public static readonly DependencyProperty SizeProperty = DependencyProperty.RegisterAttached(
        "Size", typeof(double), typeof(Press), new PropertyMetadata(0.95));

    public static double GetSize(DependencyObject element) => (double)element.GetValue(SizeProperty);

    public static void SetSize(DependencyObject element, double value) => element.SetValue(SizeProperty, value);

    public static readonly DependencyProperty IsDownProperty = DependencyProperty.RegisterAttached(
        "IsDown", typeof(bool), typeof(Press), new PropertyMetadata(false, OnIsDownChanged));

    public static bool GetIsDown(DependencyObject element) => (bool)element.GetValue(IsDownProperty);

    public static void SetIsDown(DependencyObject element, bool value) => element.SetValue(IsDownProperty, value);

    private static void OnIsDownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement part) return;
        bool down = (bool)e.NewValue;
        if (part.RenderTransform is not ScaleTransform { IsFrozen: false } scale)
        {
            part.RenderTransformOrigin = new Point(0.5, 0.5);
            part.RenderTransform = scale = new ScaleTransform();
        }
        // without animations in Windows it changes at once
        var time = SystemParameters.ClientAreaAnimation ? (down ? In : Out) : new Duration(TimeSpan.Zero);
        var change = new DoubleAnimation(down ? Math.Max(GetSize(part), 1 - 2 * Edge / Math.Max(part.RenderSize.Width, 1)) : 1, time) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, change);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, change);
    }
}
