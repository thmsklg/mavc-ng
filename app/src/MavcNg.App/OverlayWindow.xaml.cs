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
/// The on-screen level display. It appears when a knob moves, sits at a chosen place above other windows,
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

    /// <summary>Shows a knob level at the chosen position (x and y 0..100) and style, and hides again after the delay.</summary>
    public void ShowLevel(int knobNumber, int level, double x, double y, string style, double hideSeconds,
        bool needle = false, bool number = true, bool indicator = true, bool background = true, bool clickable = false,
        double scale = 0.6, double opacity = 0.6, bool name = true, string? title = null)
    {
        if (style == "percent") style = "both";   // the old number-only style now always has its bar
        Clickable = clickable;
        ApplyClickThrough();
        ApplyStyle(style, number, name);
        ApplyParts(needle, indicator, background, scale, opacity);

        TitleText.Text = title ?? $"Knob {knobNumber}";   // "#2 Discord" when the knob has a name
        DialName.Text = $"{knobNumber}";   // the arc's gap is narrow: the number alone reads well there
        BarPercentText.Text = $"{level}%";
        LevelText.Text = $"{level}%";
        LevelFill.Width = LevelBar.Width * Math.Clamp(level, 0, 100) / 100.0;
        DialText.Text = $"{level}";
        ValuePath.Data = Arc(level);
        PointerPath.Data = Pointer(level);
        PlaceIndicator(level);
        CentreNumber();

        PositionAt(x, y);
        if (!IsVisible) Show();

        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.5, hideSeconds));
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>
    /// Every style shows three things: the level as a picture (arc or bar), the percentage, and which knob it is.
    /// The percentage and the knob name can each be switched off.
    /// </summary>
    private void ApplyStyle(string style, bool number, bool name)
    {
        bool dial = style is "dial" or "ring";
        bool bar = style == "bar";
        DialPanel.Visibility = Show(dial);
        DialText.Visibility = Show(dial && number);
        DialName.Visibility = Show(dial && name);

        TitleRow.Visibility = Show(!dial && (name || (bar && number)));
        TitleText.Visibility = Show(name);
        BarPercentText.Visibility = Show(bar && number);
        LevelText.Visibility = Show(style == "both" && number);
        LevelBar.Visibility = Show(!dial);

        // The ring is the slimmer arc.
        double width = style == "ring" ? 5 : 9;
        TrackPath.StrokeThickness = width;
        ValuePath.StrokeThickness = width;
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Needle, indicator, background, size and opacity, as chosen in the settings.</summary>
    private void ApplyParts(bool needle, bool indicator, bool background, double scale, double opacity)
    {
        PointerPath.Visibility = Show(DialPanel.Visibility == Visibility.Visible && needle);
        IndicatorDot.Visibility = indicator ? Visibility.Visible : Visibility.Collapsed;

        Card.Background = background
            ? new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(opacity, 0.2, 1.0) * 255), 0x20, 0x20, 0x20))
            : Brushes.Transparent;
        Card.BorderThickness = background ? new Thickness(1) : new Thickness(0);

        Card.LayoutTransform = new ScaleTransform(scale, scale);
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

    /// <summary>
    /// Places the overlay at x and y, each 0..100 across the work area (the screen without the taskbar).
    /// 0 puts the overlay's left or top edge at the screen edge, 100 its right or bottom edge, so it never leaves the screen.
    /// </summary>
    private void PositionAt(double x, double y)
    {
        Rect area = SystemParameters.WorkArea;

        // Measure the card itself. Its desired size includes its margin and its scale transform, and measuring
        // works before the window is shown, so the window is never sized from a stale or empty layout.
        Card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = Math.Max(1, Math.Ceiling(Card.DesiredSize.Width));
        double h = Math.Max(1, Math.Ceiling(Card.DesiredSize.Height));
        Width = w;
        Height = h;

        // The same gap on every side, to the screen edges and to the taskbar: the window sits Edge px in,
        // and the card has its own 6 px margin inside the window, so the visible gap is 12 px everywhere.
        const double Edge = 6;
        double fx = Math.Clamp(x, 0, 100) / 100.0;
        double fy = Math.Clamp(y, 0, 100) / 100.0;
        Left = area.Left + Edge + fx * Math.Max(0, area.Width - w - 2 * Edge);
        Top = area.Top + Edge + fy * Math.Max(0, area.Height - h - 2 * Edge);
    }
}
