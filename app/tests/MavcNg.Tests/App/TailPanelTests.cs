using System.Windows;
using System.Windows.Controls;
using MavcNg.App.Helpers;

namespace MavcNg.Tests.App;

/// <summary>The "+" behind a knob's targets: always right behind the last one, on its line.</summary>
public class TailPanelTests
{
    [Theory]
    [InlineData(400, new double[] { }, 0, 0)]
    [InlineData(400, new double[] { 100 }, 100, 0)]
    [InlineData(400, new double[] { 100, 100, 150 }, 350, 0)]
    [InlineData(300, new double[] { 100, 100, 150 }, 150, 36)]   // the third wraps, and the button goes with it
    [InlineData(230, new double[] { 100, 100 }, 100, 36)]        // two would fit, but not with the button
    public void TheButtonFollowsTheLastItem(double width, double[] items, double x, double y)
    {
        Point at = default;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { at = Place(width, items); }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);   // WPF controls need one
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(x, at.X, 1.0);
        Assert.Equal(y, at.Y, 1.0);
    }

    private static Point Place(double width, double[] items)
    {
        var list = new ItemsControl { ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel))) };
        foreach (double item in items) list.Items.Add(new Border { Width = item, Height = 36 });
        var button = new Border { Width = 32, Height = 32 };
        var panel = new TailPanel { Children = { list, button } };
        panel.Measure(new Size(width, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, width, panel.DesiredSize.Height));
        return button.TranslatePoint(default, panel);
    }
}
