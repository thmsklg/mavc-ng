using System.Windows;
using System.Windows.Media;
// Explicit names: an app that also uses WinForms has these twice
using Brush = System.Windows.Media.Brush;
using Size = System.Windows.Size;

namespace HouseStyle.Controls;

/// <summary>
/// Thin progress bar: 6 px high, fully rounded, grey track and a dim accent fill (red with <see cref="Danger"/>).
/// Drawn in OnRender with no animation, so a live value never flickers like the themed ProgressBar. It stretches
/// to the width it gets. Colours come from the theme brushes and follow a theme or accent change.
/// </summary>
public sealed class Meter : FrameworkElement
{
    public const double BarHeight = 6;

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(Meter),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            null, (_, v) => double.IsNaN((double)v) ? 0.0 : Math.Clamp((double)v, 0.0, 1.0)));

    public static readonly DependencyProperty DangerProperty = DependencyProperty.Register(
        nameof(Danger), typeof(bool), typeof(Meter),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    static readonly DependencyProperty TrackBrushProperty = Brush(nameof(TrackBrush));
    static readonly DependencyProperty FillBrushProperty = Brush(nameof(FillBrush));
    static readonly DependencyProperty DangerBrushProperty = Brush(nameof(DangerBrush));

    static DependencyProperty Brush(string name) => DependencyProperty.Register(
        name, typeof(Brush), typeof(Meter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Meter()
    {
        SetResourceReference(TrackBrushProperty, "BrushLine");
        SetResourceReference(FillBrushProperty, "BrushAccentDim");
        SetResourceReference(DangerBrushProperty, "BrushDanger");
        SnapsToDevicePixels = true;
    }

    /// <summary>How far, from 0 to 1.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Red fill, for a level that is bad when high (disk full) or a failed task.</summary>
    public bool Danger
    {
        get => (bool)GetValue(DangerProperty);
        set => SetValue(DangerProperty, value);
    }

    Brush? TrackBrush => (Brush?)GetValue(TrackBrushProperty);
    Brush? FillBrush => (Brush?)GetValue(FillBrushProperty);
    Brush? DangerBrush => (Brush?)GetValue(DangerBrushProperty);

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, BarHeight);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        if (w <= 0) return;

        dc.DrawRoundedRectangle(TrackBrush, null, new Rect(0, 0, w, BarHeight), BarHeight / 2, BarHeight / 2);

        double fill = w * Value;
        if (fill <= 0) return;
        double r = Math.Min(BarHeight / 2, fill / 2);
        dc.DrawRoundedRectangle(Danger ? DangerBrush : FillBrush, null, new Rect(0, 0, fill, BarHeight), r, r);
    }
}
