using System.Windows;
using System.Windows.Threading;

namespace MavcNg.App;

/// <summary>
/// The small on-screen level display. It appears when a knob moves, sits in a chosen corner above other windows,
/// and hides again after a short pause. It never takes focus or mouse clicks.
/// </summary>
public partial class OverlayWindow : Window
{
    private readonly DispatcherTimer _hideTimer = new();

    public OverlayWindow()
    {
        InitializeComponent();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };
    }

    /// <summary>Shows a knob level in the given corner. "Focus" and clicks go through to the window below.</summary>
    public void ShowLevel(int knobNumber, int level, string corner, double hideSeconds)
    {
        TitleText.Text = $"Knob {knobNumber}";
        LevelText.Text = $"{level}%";
        LevelBar.Value = level;

        PositionIn(corner);
        if (!IsVisible) Show();

        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(0.5, hideSeconds));
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void PositionIn(string corner)
    {
        Rect area = SystemParameters.WorkArea;
        // Wait for the size to be known before placing the window.
        UpdateLayout();
        double w = ActualWidth > 0 ? ActualWidth : 260;
        double h = ActualHeight > 0 ? ActualHeight : 120;

        bool left = corner.StartsWith("Left", StringComparison.OrdinalIgnoreCase)
                    || corner.StartsWith("TopLeft", StringComparison.OrdinalIgnoreCase);
        bool top = corner.StartsWith("Top", StringComparison.OrdinalIgnoreCase);

        Left = left ? area.Left + 16 : area.Right - w - 16;
        Top = top ? area.Top + 16 : area.Bottom - h - 16;
    }
}
