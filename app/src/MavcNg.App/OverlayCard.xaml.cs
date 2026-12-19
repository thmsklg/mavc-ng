using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// WinForms is imported implicitly; these names exist in both libraries.
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

/// <summary>How the overlay looks: the settings every card shares.</summary>
public sealed record OverlayLook(string Style, bool Needle = false, bool Number = true, bool Indicator = true, bool Name = true,
    bool Background = true, double Scale = 0.6, double Opacity = 0.6);

/// <summary>
/// One knob on the overlay: a dial, a slim ring, a bar, or a large number with a bar, as chosen in the settings.
/// The dial covers the whole 270 degree travel of a potentiometer: 0% at the lower left, 100% at the lower right.
/// </summary>
public partial class OverlayCard : UserControl
{
    private const double DialSize = 112;
    private const double Center = DialSize / 2;
    private const double Radius = 46;

    // A potentiometer travels 270 degrees: from the lower left, over the top, to the lower right.
    private const double StartAngle = 225;
    private const double Sweep = 270;

    public OverlayCard()
    {
        InitializeComponent();
        TrackPath.Data = Arc(100);
    }

    /// <summary>
    /// Draws one knob. <paramref name="active"/> is the knob being turned; when all knobs are shown, the others
    /// are dimmed so the eye goes to the one that moves.
    /// </summary>
    public void Show(int knobNumber, string? title, int level, OverlayLook look, bool active = true)
    {
        string style = look.Style == "percent" ? "both" : look.Style;   // the old number-only style now always has its bar
        ApplyStyle(style, look.Number, look.Name);
        ApplyParts(look);
        Opacity = active ? 1.0 : 0.5;

        TitleText.Text = title ?? $"Knob {knobNumber}";   // "#2 Discord" when the knob has a name
        DialName.Text = $"{knobNumber}";                   // the arc's gap is narrow: the number alone reads well there
        BarPercentText.Text = $"{level}%";
        LevelText.Text = $"{level}%";
        LevelFill.Width = LevelBar.Width * Math.Clamp(level, 0, 100) / 100.0;
        DialText.Text = $"{level}";
        ValuePath.Data = Arc(level);
        PointerPath.Data = Pointer(level);
        PlaceIndicator(level);
        CentreNumber();
    }

    /// <summary>
    /// Every style shows three things: the level as a picture (arc or bar), the percentage, and which knob it is.
    /// The percentage and the knob name can each be switched off.
    /// </summary>
    private void ApplyStyle(string style, bool number, bool name)
    {
        bool dial = style is "dial" or "ring";
        bool bar = style == "bar";
        DialPanel.Visibility = Visible(dial);
        DialText.Visibility = Visible(dial && number);
        DialName.Visibility = Visible(dial && name);

        TitleRow.Visibility = Visible(!dial && (name || (bar && number)));
        TitleText.Visibility = Visible(name);
        BarPercentText.Visibility = Visible(bar && number);
        LevelText.Visibility = Visible(style == "both" && number);
        LevelBar.Visibility = Visible(!dial);

        // The ring is the slimmer arc.
        double width = style == "ring" ? 5 : 9;
        TrackPath.StrokeThickness = width;
        ValuePath.StrokeThickness = width;
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Needle, indicator, background, size and opacity, as chosen in the settings.</summary>
    private void ApplyParts(OverlayLook look)
    {
        PointerPath.Visibility = Visible(DialPanel.Visibility == Visibility.Visible && look.Needle);
        IndicatorDot.Visibility = Visible(look.Indicator);

        Card.Background = look.Background
            ? new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(look.Opacity, 0.0, 1.0) * 255), 0x20, 0x20, 0x20))
            : Brushes.Transparent;
        Card.BorderThickness = look.Background && look.Opacity >= 0.05 ? new Thickness(1) : new Thickness(0);

        Card.LayoutTransform = new ScaleTransform(look.Scale, look.Scale);
    }

    /// <summary>Puts the number exactly in the middle of the dial, using its measured size.</summary>
    private void CentreNumber()
    {
        DialText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size size = DialText.DesiredSize;
        Canvas.SetLeft(DialText, Center - size.Width / 2);
        Canvas.SetTop(DialText, Center - size.Height / 2 - 2);  // optically centred: digits sit low in their line box

        // The knob name: centred in the gap between the arc's two ends, level with them.
        DialName.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size nameSize = DialName.DesiredSize;
        double endsY = PointOnCircle(StartAngle).Y;
        Canvas.SetLeft(DialName, Center - nameSize.Width / 2);
        Canvas.SetTop(DialName, endsY - nameSize.Height / 2);
    }

    /// <summary>Moves the white dot onto the arc at the current level.</summary>
    private void PlaceIndicator(int level)
    {
        Point p = PointOnCircle(StartAngle - Sweep * Math.Clamp(level, 0, 100) / 100.0);
        Canvas.SetLeft(IndicatorDot, p.X - IndicatorDot.Width / 2);
        Canvas.SetTop(IndicatorDot, p.Y - IndicatorDot.Height / 2);
    }

    /// <summary>The arc from the start of travel to the given level, in the dial's coordinates.</summary>
    private static Geometry Arc(double level)
    {
        double clamped = Math.Clamp(level, 0, 100);
        if (clamped <= 0.5)
            return Geometry.Empty;

        Point start = PointOnCircle(StartAngle);
        double sweep = Sweep * clamped / 100.0;
        Point end = PointOnCircle(StartAngle - sweep);

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new Size(Radius, Radius),
            IsLargeArc = sweep > 180,
            SweepDirection = SweepDirection.Clockwise,
        });
        return new PathGeometry(new[] { figure });
    }

    /// <summary>A short line from near the centre toward the current level.</summary>
    private static Geometry Pointer(double level)
    {
        double angle = StartAngle - Sweep * Math.Clamp(level, 0, 100) / 100.0;
        Point from = PointOnCircle(angle, Radius * 0.62);   // starts outside the number, so the two never overlap
        Point to = PointOnCircle(angle, Radius - 6);
        var figure = new PathFigure { StartPoint = from, IsClosed = false };
        figure.Segments.Add(new LineSegment(to, true));
        return new PathGeometry(new[] { figure });
    }

    private static Point PointOnCircle(double degrees, double radius = Radius) =>
        new(Center + radius * Math.Cos(Radians(degrees)), Center - radius * Math.Sin(Radians(degrees)));

    private static double Radians(double degrees) => degrees * Math.PI / 180.0;
}
