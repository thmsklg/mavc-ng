using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
public partial class CalibrationView : System.Windows.Controls.UserControl
{
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _timer;
    private KnobViewModel? _knob;
    private bool _loading;

    public CalibrationView(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) => Refresh();
        SizeChanged += (_, _) => Arrange();
        // The bars only update while the page is shown.
        IsVisibleChanged += (_, _) => { if (IsVisible) _timer.Start(); else _timer.Stop(); };
    }

    /// <summary>Below this width the three panels are stacked and the page scrolls; it never makes the window bigger.</summary>
    private const double NarrowBelow = 760;
    private bool? _narrow;
    private int _knobColumns;

    /// <summary>Wide: knobs, steps and feel side by side. Narrow: the same three stacked, with the buttons last.</summary>
    private void Arrange()
    {
        bool narrow = ActualWidth > 0 && ActualWidth < NarrowBelow;
        int columns = !narrow ? 1 : ActualWidth < 440 ? 2 : 3;
        if (_knobColumns != columns)
        {
            _knobColumns = columns;
            KnobList.ItemsPanel = (ItemsPanelTemplate)Resources[$"KnobColumns{columns}"];
        }
        if (_narrow == narrow) return;
        _narrow = narrow;
        Scroller.VerticalScrollBarVisibility = narrow ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        Layout.ColumnDefinitions[0].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(180);
        Layout.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Layout.ColumnDefinitions[2].Width = narrow ? new GridLength(0) : new GridLength(320);
        Layout.RowDefinitions[0].Height = narrow ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        Layout.Margin = new Thickness(0, 0, narrow ? 12 : 0, 0);   // keeps the panels clear of the scrollbar
        ResetButton.Margin = new Thickness(0, narrow ? 20 : 0, 0, 0);
        Place(KnobsCard, 0, 0, 12);
        Place(StepsCard, 1, 1, 12);
        Place(FeelCard, 2, 2, 0);

        void Place(FrameworkElement card, int stackedRow, int column, double gap)
        {
            Grid.SetRow(card, narrow ? stackedRow : 0);
            Grid.SetColumn(card, narrow ? 0 : column);
            Grid.SetColumnSpan(card, narrow ? 3 : 1);
            card.Margin = narrow ? new Thickness(0, 0, 0, 12) : new Thickness(0, 0, gap, 0);
        }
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

    /// <summary>While linked, one dead zone sets both ends, so only one is shown.</summary>
    private void ShowLink()
    {
        bool linked = LinkToggle.IsChecked == true;
        DeadEndPanel.Visibility = linked ? Visibility.Collapsed : Visibility.Visible;
        DeadStartHeader.Title = linked ? "DEAD ZONE" : "DEAD ZONE AT THE START";
        if (linked) DeadEnd.Value = DeadStart.Value;
    }

    private void Link_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        ShowLink();
        ApplyDraft();
    }

    private void Settings_Changed(object? sender, EventArgs e)
    {
        if (_loading) return;
        if (ReferenceEquals(sender, DeadStart) && LinkToggle.IsChecked == true) DeadEnd.Value = DeadStart.Value;
        ApplyDraft();
    }

    /// <summary>Every change goes straight to the knob; the sidebar Save keeps it.</summary>
    private void ApplyDraft()
    {
        if (_knob is null) return;
        _knob.ApplyCalibration(Draft());
        HintText.Text = "Changes are on. Press Save in the sidebar to keep them.";
        Refresh();
        DrawPreview();
    }

    /// <summary>The settings the sliders currently describe, with the knob's measured range.</summary>
    private Calibration Draft()
    {
        if (_knob is null) return Calibration.Identity;
        int? end = LinkToggle.IsChecked == true ? null : (int)DeadEnd.Value;
        // Keep the measured range (and that it was measured); the draft also switches the calibration on.
        return (_knob.Calibration with { DeadZonePercent = (int)DeadStart.Value, Curve = Curve.Value, DeadZoneEndPercent = end, Off = false }).Clamped();
    }

    private void Sweep_Click(object sender, RoutedEventArgs e)
    {
        if (_knob is null) return;
        if (_knob.IsRecording) FinishSweep();
        else StartSweep();
    }

    /// <summary>The knob being swept. It stays the same even when another knob is picked in the list meanwhile.</summary>
    private KnobViewModel? _sweeping;

    private void StartSweep()
    {
        if (_knob is null) return;
        if (_sweeping is { IsRecording: true } other && !ReferenceEquals(other, _knob)) other.StopCalibration();
        _sweeping = _knob;
        _knob.StartCalibration();
        _lastRaw = _knob.Raw;
        _stillSince = DateTime.UtcNow;
        HintText.Text = "Turn the knob all the way down and all the way up. It stops by itself.";
        Refresh();
    }

    private void FinishSweep()
    {
        KnobViewModel? knob = _sweeping is { IsRecording: true } ? _sweeping : _knob;
        if (knob is not { IsRecording: true }) return;
        bool kept = knob.StopCalibration();
        _sweeping = null;
        HintText.Text = kept
            ? $"Done: {knob.LongTitle} goes from {knob.Calibration.Min}% to {knob.Calibration.Max}%. It is calibrated."
            : "That was too short to use. Press Start and turn the knob all the way down and all the way up.";
        Refresh();
        DrawPreview();
    }

    /// <summary>
    /// The circle in the knob list. On a calibrated knob it switches the calibration (the binding does that).
    /// On a knob that is not calibrated yet, it starts calibrating that knob.
    /// </summary>
    private void CalibrationToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton toggle || toggle.DataContext is not KnobViewModel knob || knob.IsCalibrated) return;
        toggle.GetBindingExpression(ToggleButton.IsCheckedProperty)?.UpdateTarget();   // stays empty until the sweep is done
        ShowFor(knob);
        if (!knob.IsRecording) StartSweep();
    }

    // The sweep stops by itself once the knob has been near both ends and then either rests for a moment
    // or is turned back towards the middle. A wobble of one step does not count as moving.
    private const int EndZone = CalibrationRecorder.EndZone;
    private static readonly TimeSpan RestTime = TimeSpan.FromMilliseconds(700);
    private int _lastRaw = -1;
    private DateTime _stillSince = DateTime.UtcNow;

    private void CheckSweepDone()
    {
        if (_sweeping is not { IsRecording: true } knob) return;
        if (Math.Abs(knob.Raw - _lastRaw) > 1)
        {
            _lastRaw = knob.Raw;
            _stillSince = DateTime.UtcNow;
        }
        bool resting = DateTime.UtcNow - _stillSince >= RestTime;
        if (knob.SweepIsDone(resting))
            FinishSweep();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (_knob is null) return;
        var answer = System.Windows.MessageBox.Show(Window.GetWindow(this),
            $"Reset {_knob.LongTitle}?\n\nThis removes its calibration, dead zones and response curve, and the knob goes back to its physical range. You would have to calibrate it again. This cannot be undone.",
            "Reset this knob", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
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


    /// <summary>Refreshes the bars, the sweep range and the step text. Runs on a timer while the window is open.</summary>
    private void Refresh()
    {
        if (_knob is null) return;

        CheckSweepDone();
        HeadingText.Text = _knob.LongTitle;
        bool recording = _knob.IsRecording;
        StepText.Text = recording
            ? "Turn the knob all the way down and all the way up. It stops by itself once it has seen both ends."
            : "Press Start, then turn the knob all the way down and all the way up. That's all: it stops by itself. " +
              "The Feel settings are optional.";
        SweepButton.Content = recording ? "Stop" : "Start";

        RawFill.Width = RawTrack.ActualWidth * Math.Clamp(_knob.Raw, 0, 100) / 100.0;
        RawText.Text = $"{_knob.Raw}%";
        OutFill.Width = OutTrack.ActualWidth * Math.Clamp(_knob.Level, 0, 100) / 100.0;
        OutText.Text = $"{_knob.Level}%";

        var sweep = _knob.SweepRange;
        RangeText.Text = sweep is { } r
            ? $"Bottom {(r.Min <= EndZone ? "✓ reached" : "not yet")}   ·   Top {(r.Max >= 100 - EndZone ? "✓ reached" : "not yet")}   ({r.Min}% to {r.Max}%)"
            : recording
                ? "Bottom not yet   ·   Top not yet"
                : _knob.IsCalibrated ? $"Measured range: {_knob.Calibration.Min}% to {_knob.Calibration.Max}%" : "Not calibrated yet";
    }

    private void Preview_SizeChanged(object sender, SizeChangedEventArgs e) => DrawPreview();

    /// <summary>Draws the response curve: the default straight line for comparison, and the curve this knob will follow.</summary>
    private void DrawPreview()
    {
        if (_knob is null) return;

        // Drawn at the canvas's own size, so lines keep their thickness however big the chart is.
        double w = PreviewCanvas.ActualWidth;
        double h = PreviewCanvas.ActualHeight;
        if (w < 1 || h < 1) return;
        PreviewCanvas.Children.Clear();

        // A quiet grid at 25, 50 and 75%, to read the curve against.
        for (int i = 1; i < 4; i++)
        {
            double x = Math.Round(w * i / 4) + 0.5, y = Math.Round(h * i / 4) + 0.5;
            foreach (var grid in new[] { new Line { X1 = x, Y1 = 0, X2 = x, Y2 = h }, new Line { X1 = 0, Y1 = y, X2 = w, Y2 = y } })
            {
                grid.StrokeThickness = 1;
                grid.SetResourceReference(Shape.StrokeProperty, "BrushLine");
                PreviewCanvas.Children.Add(grid);
            }
        }

        var diagonal = new Line
        {
            X1 = 0,
            Y1 = h,
            X2 = w,
            Y2 = 0,
            Stroke = Application.Current.Resources["BrushMuted"] as Brush ?? Brushes.Gray,
            StrokeDashArray = new DoubleCollection { 4, 4 },
            StrokeThickness = 1,
            Opacity = 0.6,
        };
        PreviewCanvas.Children.Add(diagonal);

        var line = new Polyline
        {
            Stroke = (Brush)Application.Current.Resources["BrushAccent"],
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round,
        };
        foreach (var (x, y) in Draft().PreviewPoints(41))
            line.Points.Add(new Point(x * w, h - y * h));
        PreviewCanvas.Children.Add(line);
    }
}
