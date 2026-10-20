using System.ComponentModel;
using System.Windows;
using MavcNg.App.ViewModels;

namespace MavcNg.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private CalibrationWindow? _calibration;
    private readonly OverlayWindow _overlay;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel(Dispatcher);
        DataContext = _viewModel;
        _viewModel.CalibrationRequested += (_, knob) => OpenCalibration(knob);
        _overlay = new OverlayWindow();
        _viewModel.LevelShown += (_, e) =>
        {
            if (!_viewModel.ShowOverlay) return;
            _overlay.ShowLevel(e.Knob + 1, e.Level, _viewModel.OverlayCorner, _viewModel.OverlayHideSeconds);
        };
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _calibration?.Close();
            _overlay.Close();
            _viewModel.Dispose();
        };
    }

    /// <summary>Opens the calibration tool for one knob, or brings it forward if it is already open.</summary>
    private void OpenCalibration(ViewModels.KnobViewModel knob)
    {
        if (_calibration is null || !_calibration.IsLoaded)
        {
            _calibration = new CalibrationWindow(_viewModel, knob) { Owner = this };
            _calibration.Show();
        }
        else
        {
            _calibration.ShowFor(knob);
        }
        _calibration.Activate();
    }

    /// <summary>Closing the window hides it to the tray. The tray menu's Exit really closes the app.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (App.IsExiting) return;
        e.Cancel = true;
        Hide();
    }

    private void HideTypedName_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddHidden(NewHiddenBox.Text);
        NewHiddenBox.Clear();
    }

    /// <summary>Brings the window back from the tray.</summary>
    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
