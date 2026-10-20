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
        PreviewCanvas.SizeChanged += (_, _) => DrawPreview();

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
        DeadZoneSlider.Value = knob.Calibration.DeadZonePercent;
        CurveSlider.Value = knob.Calibration.Curve;
        _loading = false;
        UpdateLabels();
        Refresh();
        DrawPreview();
    }

    private void Settings_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        UpdateLabels();
        DrawPreview();
    }

    private void UpdateLabels()
    {
        DeadZoneValue.Text = $"{(int)DeadZoneSlider.Value}%";
        CurveValue.Text = CurveSlider.Value.ToString("0.00");
    }

    /// <summary>The settings the sliders currently describe, with the knob's measured range.</summary>
    private Calibration Draft()
    {
        if (_knob is null) return Calibration.Identity;
        var measured = _knob.Calibration;
        return new Calibration(measured.Min, measured.Max, (int)DeadZoneSlider.Value, CurveSlider.Value).Clamped();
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
        DeadZoneSlider.Value = 0;
        CurveSlider.Value = 1.0;
        _loading = false;
        _knob.ResetCalibration();
        UpdateLabels();
        HintText.Text = "Knob reset to its physical range.";
        DrawPreview();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Refreshes the bars, the sweep range and the step text. Runs on a timer while the window is open.</summary>
    private void Refresh()
    {
        if (_knob is null) return;

        HeadingText.Text = _knob.Title;
        bool recording = _knob.IsRecording;
        StepText.Text = recording
            ? "Turn the knob slowly from its physical minimum to its maximum. Then press Stop."
            : "1. Press Start sweep.  2. Turn the knob slowly from one end to the other.  3. Press Stop. Then choose the feel and press Apply.";
        SweepButton.Content = recording ? "Stop sweep" : "Start sweep";

        RawBar.Value = _knob.Raw;
        RawText.Text = $"Hardware position: {_knob.Raw}%";
        OutBar.Value = _knob.Level;
        OutText.Text = $"Output: {_knob.Level}%";

        var sweep = _knob.SweepRange;
        RangeText.Text = sweep is { } r
            ? $"Sweep so far: {r.Min}% to {r.Max}%"
            : $"Measured range: {_knob.CalibrationText}";
    }

    /// <summary>Draws the response curve: the default straight line for comparison, and the curve this knob will follow.</summary>
    private void DrawPreview()
    {
        if (_knob is null) return;

        double w = PreviewCanvas.ActualWidth > 0 ? PreviewCanvas.ActualWidth : 300;
        double h = PreviewCanvas.ActualHeight > 0 ? PreviewCanvas.ActualHeight : 180;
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
