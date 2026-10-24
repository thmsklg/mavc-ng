using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MavcNg.App.ViewModels;
using MavcNg.Core.Knobs;

// Explicit names: WinForms is imported implicitly, and these names exist in both libraries.
using Application = System.Windows.Application;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Point = System.Windows.Point;

namespace MavcNg.App;

/// <summary>
/// Guided calibration for one knob at a time: sweep to measure the real range, then choose the dead zone
/// and response curve while watching the hardware and output bars and the response preview.
/// </summary>
public partial class CalibrationWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _timer;
    private KnobViewModel? _knob;
    private bool _loading;

    public CalibrationWindow(MainViewModel viewModel, KnobViewModel knob)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => _timer.Start();
        Closed += (_, _) => _timer.Stop();

        ShowFor(knob);
    }

    /// <summary>Selects a knob in the picker and loads its current settings.</summary>
    public void ShowFor(KnobViewModel knob)
    {
        KnobList.SelectedItem = knob;
        LoadKnob(knob);
    }

    private void KnobList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (KnobList.SelectedItem is KnobViewModel knob)
            LoadKnob(knob);
    }

    private void LoadKnob(KnobViewModel knob)
    {
        _knob = knob;
        _loading = true;
        DeadStart.Value = knob.Calibration.DeadZonePercent;
        DeadEnd.Value = knob.Calibration.EndDeadZone;
        LinkToggle.IsChecked = knob.Calibration.DeadZonesLinked;
        Curve.Value = knob.Calibration.Curve;
        _loading = false;
        ShowLink();
        Refresh();
        DrawPreview();
    }

    /// <summary>While linked, the end box follows the start and cannot be changed on its own.</summary>
    private void ShowLink()
    {
        bool linked = LinkToggle.IsChecked == true;
        DeadEnd.IsEnabled = !linked;
        DeadEnd.Opacity = linked ? 0.5 : 1.0;
        if (linked) DeadEnd.Value = DeadStart.Value;
    }

    private void Link_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        ShowLink();
        DrawPreview();
    }

    private void Settings_Changed(object? sender, EventArgs e)
    {
        if (_loading) return;
        if (ReferenceEquals(sender, DeadStart) && LinkToggle.IsChecked == true) DeadEnd.Value = DeadStart.Value;
        DrawPreview();
    }

    /// <summary>The settings the sliders currently describe, with the knob's measured range.</summary>
    private Calibration Draft()
    {
        if (_knob is null) return Calibration.Identity;
        var measured = _knob.Calibration;
        int? end = LinkToggle.IsChecked == true ? null : (int)DeadEnd.Value;
        return new Calibration(measured.Min, measured.Max, (int)DeadStart.Value, Curve.Value, end).Clamped();
    }

    private void Sweep_Click(object sender, RoutedEventArgs e)
    {
        if (_knob is null) return;

        if (_knob.IsRecording)
        {
            bool kept = _knob.StopCalibration();
            HintText.Text = kept
                ? $"Range measured: {_knob.CalibrationBadge}. Choose the feel, then Apply."
                : "That sweep was too short to use. Turn the knob fully from one end to the other.";
        }
        else
        {
            _knob.StartCalibration();
            HintText.Text = "Recording. Turn the knob slowly from its minimum to its maximum, then press Stop.";
        }
        Refresh();
        DrawPreview();
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_knob is null) return;
        _knob.ApplyCalibration(Draft());
        HintText.Text = "Applied. Save on the main window to keep it.";
        Refresh();
        DrawPreview();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (_knob is null) return;
        _loading = true;
        DeadStart.Value = 0;
        DeadEnd.Value = 0;
        LinkToggle.IsChecked = true;
        Curve.Value = 1.0;
        _loading = false;
        ShowLink();
        _knob.ResetCalibration();
        HintText.Text = "Knob reset to its physical range.";
        DrawPreview();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Refreshes the bars, the sweep range and the step text. Runs on a timer while the window is open.</summary>
    private void Refresh()
    {
        if (_knob is null) return;

        HeadingText.Text = _knob.LongTitle;
        bool recording = _knob.IsRecording;
        StepText.Text = recording
            ? "Turn the knob slowly from its physical minimum to its maximum. Then press Stop."
            : "1. Press Start sweep.  2. Turn the knob slowly from one end to the other.  3. Press Stop. Then choose the feel and press Apply.";
        SweepButton.Content = recording ? "Stop sweep" : "Start sweep";

        RawFill.Width = RawTrack.ActualWidth * Math.Clamp(_knob.Raw, 0, 100) / 100.0;
        RawText.Text = $"Hardware position: {_knob.Raw}%";
        OutFill.Width = OutTrack.ActualWidth * Math.Clamp(_knob.Level, 0, 100) / 100.0;
        OutText.Text = $"Output: {_knob.Level}%";

        var sweep = _knob.SweepRange;
        RangeText.Text = sweep is { } r
            ? $"Sweep so far: {r.Min}% to {r.Max}%"
            : $"Measured range: {_knob.Calibration.Min}% to {_knob.Calibration.Max}%";
    }

    /// <summary>Draws the response curve: the default straight line for comparison, and the curve this knob will follow.</summary>
    private void DrawPreview()
    {
        if (_knob is null) return;

        // The canvas always has a fixed 300 x 180 drawing area; the Viewbox scales it to fit.
        const double w = 300;
        const double h = 180;
        PreviewCanvas.Children.Clear();

        var diagonal = new Line
        {
            X1 = 0, Y1 = h, X2 = w, Y2 = 0,
            Stroke = Application.Current.Resources["BrushMuted"] as Brush ?? Brushes.Gray,
            StrokeDashArray = new DoubleCollection { 4, 4 },
            StrokeThickness = 1,
            Opacity = 0.6,
        };
        PreviewCanvas.Children.Add(diagonal);

        var line = new Polyline
        {
            Stroke = (Brush)Application.Current.Resources["BrushAccent"],
            StrokeThickness = 3,
            StrokeLineJoin = PenLineJoin.Round,
        };
        foreach (var (x, y) in Draft().PreviewPoints(41))
            line.Points.Add(new Point(x * w, h - y * h));
        PreviewCanvas.Children.Add(line);
    }
}
