using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// WinForms is imported implicitly; these names exist in both libraries.
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

// WinForms is imported implicitly; these names exist in both libraries.
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MavcNg.App;

/// <summary>
/// The on-screen level display. It appears when a knob moves, sits in a chosen corner above other windows,
/// and hides after a short pause. It never takes focus or mouse clicks.
/// The style decides what is shown: a potentiometer dial, an open ring, a bar, a percentage, or percentage with bar.
/// </summary>
public partial class OverlayWindow : Window
{
    private const double DialSize = 128;
    private const double Radius = 50;
    private const double Center = DialSize / 2;

    // A potentiometer travels 270 degrees: from the lower left, over the top, to the lower right.
    private const double StartAngle = 225;
    private const double Sweep = 270;

    private readonly DispatcherTimer _hideTimer = new();

    public OverlayWindow()
    {
        InitializeComponent();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };
        TrackPath.Data = Arc(100);
    }

    /// <summary>Shows a knob level in the chosen corner and style, and hides again after the delay.</summary>
    public void ShowLevel(int knobNumber, int level, string corner, string style, double hideSeconds,
        bool needle = true, bool number = true, bool background = true, string size = "medium", double opacity = 0.6)
    {
        ApplyStyle(style);
        ApplyParts(needle, number, background, size, opacity);
        TitleText.Text = $"Knob {knobNumber}";
        LevelText.Text = $"{level}%";
        LevelBar.Value = level;
        DialText.Text = $"{level}";
        CentreNumber();
        ValuePath.Data = Arc(level);
        PointerPath.Data = Pointer(level);

        PositionIn(corner);
        if (!IsVisible) Show();

        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.5, hideSeconds));
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>Puts the number exactly in the middle of the dial, using its measured size.</summary>
    private void CentreNumber()
    {
        DialText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = DialText.DesiredSize;
        DialText.Margin = new Thickness(Center - size.Width / 2, Center - size.Height / 2, 0, 0);
    }

    /// <summary>Needle, number, background and size, as chosen in the settings.</summary>
    private void ApplyParts(bool needle, bool number, bool background, string size, double opacity)
    {
        if (PointerPath.Visibility == Visibility.Visible)
            PointerPath.Visibility = needle ? Visibility.Visible : Visibility.Collapsed;
        if (DialText.Visibility == Visibility.Visible)
            DialText.Visibility = number ? Visibility.Visible : Visibility.Collapsed;
        Card.Background = background
            ? new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(opacity, 0.2, 1.0) * 255), 0x20, 0x20, 0x20))
            : Brushes.Transparent;
        Card.BorderThickness = background ? new Thickness(1) : new Thickness(0);
        double scale = size switch { "small" => 0.55, "large" => 1.1, _ => 0.8 };
        Card.LayoutTransform = new ScaleTransform(scale, scale);
    }

    /// <summary>Shows only the parts the style asks for.</summary>
    private void ApplyStyle(string style)
    {
        bool dial = style is "dial" or "ring";
        bool pointer = style == "dial";
        bool text = style is "percent" or "both";
        bool bar = style is "bar" or "both";

        DialPanel.Visibility = dial ? Visibility.Visible : Visibility.Collapsed;
        PointerPath.Visibility = pointer ? Visibility.Visible : Visibility.Collapsed;
        DialText.Visibility = style == "dial" ? Visibility.Visible : Visibility.Collapsed;
        TitleText.Visibility = dial ? Visibility.Collapsed : Visibility.Visible;
        LevelText.Visibility = text ? Visibility.Visible : Visibility.Collapsed;
        LevelBar.Visibility = bar ? Visibility.Visible : Visibility.Collapsed;

        // The ring is slimmer and shows no number; the dial shows the number in the middle.
        double width = style == "ring" ? 4 : 9;
        TrackPath.StrokeThickness = width;
        ValuePath.StrokeThickness = width;
        if (style == "ring")
            DialPanel.Height = DialSize;
    }

    /// <summary>The arc from the start of travel to the given level, as a path in the dial's coordinates.</summary>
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

    /// <summary>A short line from the centre toward the current level, like a pointer on a dial.</summary>
    private static Geometry Pointer(double level)
    {
        double angle = StartAngle - Sweep * Math.Clamp(level, 0, 100) / 100.0;
        Point from = new(Center + (Radius * 0.35) * Math.Cos(Radians(angle)), Center - (Radius * 0.35) * Math.Sin(Radians(angle)));
        Point to = PointOnCircle(angle, Radius - 6);
        var figure = new PathFigure { StartPoint = from, IsClosed = false };
        figure.Segments.Add(new LineSegment(to, true));
        return new PathGeometry(new[] { figure });
    }

    private static Point PointOnCircle(double degrees, double radius = Radius) =>
        new(Center + radius * Math.Cos(Radians(degrees)), Center - radius * Math.Sin(Radians(degrees)));

    private static double Radians(double degrees) => degrees * Math.PI / 180.0;

    private void PositionIn(string corner)
    {
        Rect area = SystemParameters.WorkArea;
        UpdateLayout();
        double w = ActualWidth > 0 ? ActualWidth : 180;
        double h = ActualHeight > 0 ? ActualHeight : 120;

        bool left = corner.Contains("Left", StringComparison.OrdinalIgnoreCase);
        bool top = corner.StartsWith("Top", StringComparison.OrdinalIgnoreCase);

        Left = left ? area.Left + 8 : area.Right - w - 8;
        Top = top ? area.Top + 8 : area.Bottom - h - 8;
    }
}
