using System;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;

namespace AppKit.Themes;

/// <summary>
/// A live level in a slider: how loud the sound is right now. Set <c>SliderLevel.Value</c> on the Slider, 0 to 1. That much
/// of the filled part lights up in a lighter accent, up to the thumb at 1; at 0 the slider looks like any other.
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

/// <summary>
/// The lit part, which the slider's template lays over its fill. A new level only changes the shape that is already drawn,
/// so many sliders can move many times a second without a layout pass.
/// </summary>
public sealed class SliderLevelBar : FrameworkElement
{
    private const double Corner = 2;   // as the fill in Theme.xaml

    private static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        "Fill", typeof(Brush), typeof(SliderLevelBar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly RectangleGeometry _lit = new();

    public SliderLevelBar()
    {
        IsHitTestVisible = false;
        SetResourceReference(FillProperty, "BrushAccentLoud");
    }

    internal void Move()
    {
        double width = ActualWidth * SliderLevel.GetValue(this);
        _lit.RadiusX = _lit.RadiusY = Math.Min(Corner, width / 2);
        _lit.Rect = new Rect(0, 0, width, ActualHeight);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        Move();
        drawing.DrawGeometry((Brush?)GetValue(FillProperty), null, _lit);
    }
}
