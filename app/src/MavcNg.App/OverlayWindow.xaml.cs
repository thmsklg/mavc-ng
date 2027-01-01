using System.Windows;
using System.Windows.Threading;

// WinForms is imported implicitly; these names exist in both libraries.
using Size = System.Windows.Size;

namespace MavcNg.App;

/// <summary>One knob for the overlay to draw: its number (1-based), its name for the bar styles, and its level.</summary>
public sealed record OverlayKnob(int Number, string? Title, int Level);

/// <summary>
/// The on-screen level display. It appears when a knob moves, sits at a chosen place above other windows,
/// and hides after a short pause. It never takes focus or mouse clicks.
/// It shows the knob that moved, or all knobs in a row with the moved one highlighted. Each knob is an OverlayCard.
/// </summary>
public partial class OverlayWindow : Window
{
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

    private void Cards_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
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
    }

    /// <summary>The overlay's drawn width, for the overlay test.</summary>
    public double ContentWidth => Cards.ActualWidth;

    /// <summary>Shows one knob level at the chosen position (x and y 0..100) and look, and hides again after the delay.</summary>
    public void ShowLevel(OverlayKnob knob, OverlayLook look, double x, double y, double hideSeconds, bool clickable = false) =>
        ShowKnobs(new[] { knob }, 0, look, x, y, hideSeconds, clickable);

    /// <summary>
    /// Shows several knobs side by side; <paramref name="active"/> is the index of the one that moved, which is
    /// highlighted while the others are dimmed.
    /// </summary>
    public void ShowKnobs(IReadOnlyList<OverlayKnob> knobs, int active, OverlayLook look, double x, double y, double hideSeconds,
        bool clickable = false)
    {
        // A turning knob redraws the overlay many times a second. Measuring it and moving and resizing its window is
        // the slow part, so that only happens when something that changes its size or place has changed: the knobs
        // shown, their names, the look, the position, or a level gaining or losing a digit.
        string layout = string.Join("|", knobs.Select(k => $"{k.Number}:{k.Title}:{Digits(k.Level)}")) + $"|{look}|{x}|{y}|{clickable}";
        bool relayout = !IsVisible || layout != _layout;
        _layout = layout;

        if (relayout)
        {
            Clickable = clickable;
            ApplyClickThrough();
        }

        // Reuse the cards: a knob turning redraws many times a second.
        while (Cards.Children.Count > knobs.Count) Cards.Children.RemoveAt(Cards.Children.Count - 1);
        while (Cards.Children.Count < knobs.Count) Cards.Children.Add(new OverlayCard());
        for (int i = 0; i < knobs.Count; i++)
            ((OverlayCard)Cards.Children[i]).Show(knobs[i].Number, knobs[i].Title, knobs[i].Level, look,
                active: knobs.Count == 1 || i == active);

        if (relayout) PositionAt(x, y);
        if (!IsVisible) Show();

        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.5, hideSeconds));
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>The live level: how loud each knob is right now (0..1), by its place in the app. The sizes stay, so nothing is measured again.</summary>
    public void ShowSound(IReadOnlyList<double> byKnob)
    {
        foreach (OverlayCard card in Cards.Children)
            card.ShowSound(card.KnobNumber <= byKnob.Count ? byKnob[card.KnobNumber - 1] : 0);
    }

    private string? _layout;

    private static int Digits(int level) => level >= 100 ? 3 : level >= 10 ? 2 : 1;

    private static void InvalidateTree(System.Windows.Media.Visual visual)
    {
        if (visual is UIElement element) element.InvalidateMeasure();
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(visual); i++)
            if (System.Windows.Media.VisualTreeHelper.GetChild(visual, i) is System.Windows.Media.Visual child) InvalidateTree(child);
    }

    /// <summary>
    /// Places the overlay at x and y, each 0..100 across the work area (the screen without the taskbar).
    /// 0 puts the overlay's left or top edge at the screen edge, 100 its right or bottom edge, so it never leaves the screen.
    /// </summary>
    private void PositionAt(double x, double y)
    {
        Rect area = SystemParameters.WorkArea;

        // Measure the cards themselves. The desired size includes their margins and scale transforms, and measuring
        // works before the window is shown, so the window is never sized from a stale or empty layout.
        // Mark the whole tree for measuring first: a parent measured with the same space reuses its old size even
        // when a card has just switched parts on or off, until the next layout pass.
        InvalidateTree(Cards);
        Cards.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = Math.Max(1, Math.Ceiling(Cards.DesiredSize.Width));
        double h = Math.Max(1, Math.Ceiling(Cards.DesiredSize.Height));
        Width = w;
        Height = h;

        // The same gap on every side, to the screen edges and to the taskbar: the window sits Edge px in,
        // and each card has its own 6 px margin inside the window, so the visible gap is 12 px everywhere.
        const double Edge = 6;
        double fx = Math.Clamp(x, 0, 100) / 100.0;
        double fy = Math.Clamp(y, 0, 100) / 100.0;
        Left = area.Left + Edge + fx * Math.Max(0, area.Width - w - 2 * Edge);
        Top = area.Top + Edge + fy * Math.Max(0, area.Height - h - 2 * Edge);
    }
}
