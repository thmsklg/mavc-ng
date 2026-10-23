using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

// WinForms is imported implicitly; these names exist in both libraries.
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MavcNg.App;

/// <summary>
/// The on-screen level display. It appears when a knob moves, sits in a chosen corner above other windows,
/// and hides after a short pause. It never takes focus or mouse clicks.
/// The dial covers the whole 270 degree travel of a potentiometer: 0% at the lower left, 100% at the lower right.
/// </summary>
public partial class OverlayWindow : Window
{
    private const double DialSize = 112;
    private const double Center = DialSize / 2;
    private const double Radius = 46;

    // A potentiometer travels 270 degrees: from the lower left, over the top, to the lower right.
    private const double StartAngle = 225;
    private const double Sweep = 270;

    private readonly DispatcherTimer _hideTimer = new();

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20;   // mouse clicks pass through the window
    private const int WS_EX_TOOLWINDOW = 0x80;    // no taskbar entry, no Alt-Tab entry

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    /// <summary>When false (the default) clicks go through the overlay to the window below it.</summary>
    public bool Clickable { get; set; }

    /// <summary>Raised when the overlay is clicked, but only when it is clickable.</summary>
    public event Action? Clicked;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyClickThrough();
    }

    /// <summary>Sets or clears the click-through style on the real window.</summary>
    public void ApplyClickThrough()
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        ex |= WS_EX_TOOLWINDOW;
        ex = Clickable ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
        SetWindowLong(hwnd, GWL_EXSTYLE, ex);
    }

    private void Card_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Clickable) Clicked?.Invoke();
    }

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
        bool needle = false, bool number = true, bool indicator = true, bool background = true, bool clickable = false,
        string size = "small", double opacity = 0.6)
    {
        Clickable = clickable;
        ApplyClickThrough();
        ApplyStyle(style);
        ApplyParts(needle, number, indicator, background, size, opacity);

        TitleText.Text = $"Knob {knobNumber}";
        LevelText.Text = $"{level}%";
        LevelBar.Value = level;
        DialText.Text = $"{level}";
        ValuePath.Data = Arc(level);
        PointerPath.Data = Pointer(level);
        PlaceIndicator(level);
        CentreNumber();

        PositionIn(corner);
        if (!IsVisible) Show();

        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.5, hideSeconds));
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>Which parts the style asks for: the dial and number, the bar, or only text.</summary>
    private void ApplyStyle(string style)
    {
        bool dial = style is "dial" or "ring";
        DialPanel.Visibility = dial ? Visibility.Visible : Visibility.Collapsed;
        PointerPath.Visibility = style == "dial" ? Visibility.Visible : Visibility.Collapsed;
        DialText.Visibility = style == "dial" ? Visibility.Visible : Visibility.Collapsed;
        TitleText.Visibility = dial ? Visibility.Collapsed : Visibility.Visible;
        LevelText.Visibility = style is "percent" or "both" ? Visibility.Visible : Visibility.Collapsed;
        LevelBar.Visibility = style is "bar" or "both" ? Visibility.Visible : Visibility.Collapsed;

        // The ring is slimmer and shows no number, so the dial stays readable at a glance.
        double width = style == "ring" ? 5 : 9;
        TrackPath.StrokeThickness = width;
        ValuePath.StrokeThickness = width;
    }

    /// <summary>Needle, number, indicator, background, size and opacity, as chosen in the settings.</summary>
    private void ApplyParts(bool needle, bool number, bool indicator, bool background, string size, double opacity)
    {
        if (PointerPath.Visibility == Visibility.Visible)
            PointerPath.Visibility = needle ? Visibility.Visible : Visibility.Collapsed;
        if (DialText.Visibility == Visibility.Visible)
            DialText.Visibility = number ? Visibility.Visible : Visibility.Collapsed;
        IndicatorDot.Visibility = indicator ? Visibility.Visible : Visibility.Collapsed;

        Card.Background = background
            ? new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(opacity, 0.2, 1.0) * 255), 0x20, 0x20, 0x20))
            : Brushes.Transparent;
        Card.BorderThickness = background ? new Thickness(1) : new Thickness(0);

        double scale = size switch { "small" => 0.55, "large" => 1.1, _ => 0.8 };
        Card.LayoutTransform = new ScaleTransform(scale, scale);
    }

    /// <summary>Puts the number exactly in the middle of the dial, using its measured size.</summary>
    private void CentreNumber()
    {
        DialText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size size = DialText.DesiredSize;
        Canvas.SetLeft(DialText, Center - size.Width / 2);
        Canvas.SetTop(DialText, Center - size.Height / 2 - 2);  // optically centred: digits sit low in their line box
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
        Point from = PointOnCircle(angle, Radius * 0.35);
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
