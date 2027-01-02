using System;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace AppKit.Themes;

/// <summary>
/// A live level in a slider: how loud the sound is right now. Set <c>SliderLevel.Value</c> on the Slider, 0 to 1. A thin line
/// runs that far along inside the filled part, up to the thumb at 1; at 0 the slider looks like any other.
/// </summary>
public static class SliderLevel
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
        "Value", typeof(double), typeof(SliderLevel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.Inherits, OnValueChanged, (_, v) => double.IsNaN((double)v) ? 0.0 : Math.Clamp((double)v, 0.0, 1.0)));

    public static double GetValue(DependencyObject slider) => (double)slider.GetValue(ValueProperty);

    public static void SetValue(DependencyObject slider, double value) => slider.SetValue(ValueProperty, value);

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => (d as SliderLevelBar)?.Move();
}

/// <summary>The colour of a live level's line, wherever it is drawn: easy to tell from the level it lies in.</summary>
public static class LiveLine
{
    /// <summary>How much of the level's colour the line keeps; the rest is black, or white on a level that is dark itself.</summary>
    private const double Tint = 0.2;

    /// <summary>Below this brightness (0 to 255) black could not be told from the level.</summary>
    private const double DarkTo = 70;

    public static Brush On(Color level)
    {
        bool dark = 0.299 * level.R + 0.587 * level.G + 0.114 * level.B < DarkTo;
        return ThemePalettes.Brush(ThemePalettes.Mix($"#{level.R:X2}{level.G:X2}{level.B:X2}", dark ? "#FFFFFF" : "#000000", Tint));
    }
}

/// <summary>
/// The line, which the slider's template lays over its fill. A new level only changes the shape that is already drawn,
/// so many sliders can move many times a second without a layout pass.
/// </summary>
public sealed class SliderLevelBar : FrameworkElement
{
    private const double Thick = 2;   // whole pixels, so it stays sharp

    private static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        "Fill", typeof(Brush), typeof(SliderLevelBar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnFillChanged));

    private readonly RectangleGeometry _line = new();
    private Brush? _brush;

    public SliderLevelBar()
    {
        IsHitTestVisible = false;
        SetResourceReference(FillProperty, "BrushAccent");   // the fill it lies in
    }

    private static void OnFillChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SliderLevelBar)d)._brush = e.NewValue is SolidColorBrush fill ? LiveLine.On(fill.Color) : null;

    internal void Move()
    {
        // The same space at its ends as above and below it
        double space = Math.Max(0, (ActualHeight - Thick) / 2);
        double width = Math.Max(0, ActualWidth * SliderLevel.GetValue(this) - 2 * space);
        _line.RadiusX = _line.RadiusY = Math.Min(Thick, width) / 2;
        _line.Rect = new Rect(space, space, width, Thick);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        Move();
        drawing.DrawGeometry(_brush, null, _line);
    }
}
