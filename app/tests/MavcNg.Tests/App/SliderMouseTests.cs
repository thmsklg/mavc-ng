using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HouseStyle.Controls;
using MavcNg.App;

namespace MavcNg.Tests.App;

/// <summary>
/// What the mouse does to a slider. The wheel: a setting stays as it is, a volume moves, unless the page is scrolling.
/// A double-click: a setting goes back to its default.
/// </summary>
public class SliderMouseTests
{
    static SliderMouseTests()
    {
        SmoothScroll.Register();
        SliderWheel.Register();
    }

    /// <summary>One notch down, first on the way in and then, if nothing took it, on the way out, as Windows sends it.</summary>
    private static bool Turn(UIElement over)
    {
        var way = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -Mouse.MouseWheelDeltaForOneLine) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
        over.RaiseEvent(way);
        if (way.Handled) return true;
        var back = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -Mouse.MouseWheelDeltaForOneLine) { RoutedEvent = UIElement.MouseWheelEvent };
        over.RaiseEvent(back);
        return back.Handled;
    }

    /// <summary>A scroll area 100 px high with these in it, then a filler of the given height.</summary>
    private static ScrollViewer Page(double filler, params UIElement[] content)
    {
        var stack = new StackPanel();
        foreach (UIElement item in content) stack.Children.Add(item);
        stack.Children.Add(new Border { Height = filler });
        var page = new ScrollViewer { Content = stack };
        page.Measure(new Size(400, 100));
        page.Arrange(new Rect(0, 0, 400, 100));
        page.UpdateLayout();
        return page;
    }

    private static Slider SliderIn(DependencyObject o)
    {
        if (o is Slider slider) return slider;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            if (SliderIn(VisualTreeHelper.GetChild(o, i)) is { } found) return found;
        return null!;
    }

    [Theory]
    [InlineData(500)]   // a page that can scroll
    [InlineData(0)]     // one that cannot, or is at its end
    public void TheWheelNeverChangesASetting(double filler) => Sta.Run(() =>
    {
        var setting = new ValueSlider { Minimum = 0, Maximum = 100, Value = 50 };
        Page(filler, setting);
        Assert.True(Turn(SliderIn(setting)));
        Assert.Equal(50, setting.Value);
    });

    [Theory]
    [InlineData(1, 1.05)]
    [InlineData(2, 1.0)]
    public void OnlyADoubleClickPutsASettingBack(int clicks, double expected) => Sta.Run(() =>
    {
        var setting = new ValueSlider { Minimum = 0.5, Maximum = 2, TickFrequency = 0.05, Decimals = 2, Value = 1.05, DefaultValue = 1.0 };
        Page(0, setting);
        var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
        typeof(MouseButtonEventArgs).GetProperty(nameof(click.ClickCount))!.SetValue(click, clicks);   // only Windows' own clicks set it
        SliderIn(setting).RaiseEvent(click);
        Assert.Equal(expected, setting.Value, 3);
    });

    [Fact]
    public void TheWheelMovesAVolumeUnlessThePageIsScrolling() => Sta.Run(() =>
    {
        var volume = new Slider { Maximum = 100, SmallChange = 2, Value = 50 };
        var beside = new Border { Height = 20, Background = Brushes.Transparent };
        Page(500, volume, beside);
        Thread.Sleep(450);   // apart from a scroll in another test
        Turn(volume);
        Assert.Equal(48, volume.Value);
        Turn(beside);        // the page starts to scroll, and the volume comes under the mouse
        Turn(volume);
        Assert.Equal(48, volume.Value);
    });
}
