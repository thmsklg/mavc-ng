using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HouseStyle.Controls;

/// <summary>
/// The mouse wheel over a slider moves it by its SmallChange a notch, as UI.slider() does on the web. Call
/// <see cref="Register"/> once at start; it then works for every slider. An app with its own wheel scrolling asks
/// <see cref="Takes"/> first and leaves the wheel alone there.
/// </summary>
public static class SliderWheel
{
    private static Slider? _last;
    private static int _rest;   // part of a notch: fine wheels and touchpads send many small turns

    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(Slider), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnWheel));

    /// <summary>Whether a wheel turn that starts at this element moves a slider.</summary>
    public static bool Takes(DependencyObject? source)
    {
        for (DependencyObject? d = source; d is Visual; d = VisualTreeHelper.GetParent(d))
            if (d is Slider { IsEnabled: true }) return true;
        return false;
    }

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not Slider { IsEnabled: true } slider) return;
        e.Handled = true;   // also at either end: the page must not start to scroll there
        if (!ReferenceEquals(slider, _last) || Math.Sign(e.Delta) != Math.Sign(_rest)) _rest = 0;
        _last = slider;
        _rest += e.Delta;
        int notches = _rest / Mouse.MouseWheelDeltaForOneLine;
        _rest %= Mouse.MouseWheelDeltaForOneLine;
        if (notches != 0)
            slider.SetCurrentValue(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
                Math.Clamp(slider.Value + notches * slider.SmallChange, slider.Minimum, slider.Maximum));
    }
}
