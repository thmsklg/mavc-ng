using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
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
        _overlay.Clicked += () => ShowFromTray();
        _viewModel.LevelShown += (_, e) =>
        {
            if (!_viewModel.ShowOverlay) return;
            _overlay.ShowLevel(e.Knob + 1, e.Level, _viewModel.OverlayCorner, _viewModel.OverlayStyle, _viewModel.OverlayHideSeconds,
                _viewModel.OverlayNeedle, _viewModel.OverlayNumber, _viewModel.OverlayIndicator, _viewModel.OverlayBackground,
                _viewModel.OverlayClickable, _viewModel.OverlaySize, _viewModel.OverlayOpacity);
        };

        _viewModel.PropertyChanged += OnViewModelChanged;
        Loaded += (_, _) => FitToContent();
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _calibration?.Close();
            _overlay.Close();
            _viewModel.Dispose();
        };
    }

    /// <summary>
    /// Opens at the size the cards need, and never smaller than that. The window can still be made bigger.
    /// The settings view is not counted, so it scrolls instead of forcing a bigger window.
    /// </summary>
    private void FitToContent()
    {
        if (Content is not FrameworkElement content) return;
        CardsView.Visibility = Visibility.Visible;
        content.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var need = content.DesiredSize;
        UpdateLayout();
        double chromeW = ActualWidth - content.ActualWidth;
        double chromeH = ActualHeight - content.ActualHeight;

        SizeToContent = SizeToContent.Manual;
        MinWidth = Math.Max(740, need.Width + chromeW);
        MinHeight = need.Height + chromeH;
        Width = Math.Max(960, MinWidth);
        Height = Math.Max(560, MinHeight);   // open at the height the cards need: no empty space above or below

        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + 60;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SettingsOpen))
            ShowSettings(_viewModel.SettingsOpen);
    }

    /// <summary>Switches the main area between the knob cards and the settings.</summary>
    private void ShowSettings(bool open)
    {
        CardsView.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        SettingsView.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) ShowSection("general");
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => _viewModel.SettingsOpen = !_viewModel.SettingsOpen;

    private void Back_Click(object sender, RoutedEventArgs e) => _viewModel.SettingsOpen = false;

    private void Section_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button b && b.Tag is string name) ShowSection(name);
    }

    /// <summary>Shows one settings section and hides the others.</summary>
    private void ShowSection(string name)
    {
        PageGeneral.Visibility = name == "general" ? Visibility.Visible : Visibility.Collapsed;
        PageAppearance.Visibility = name == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        PageOverlay.Visibility = name == "overlay" ? Visibility.Visible : Visibility.Collapsed;
        PageApps.Visibility = name == "apps" ? Visibility.Visible : Visibility.Collapsed;
        PageHardware.Visibility = name == "hardware" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CalibrateFromSettings_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SettingsOpen = false;
        _viewModel.OpenCalibrationFromSettings();
    }

    private void AddApp_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddKnownApp(NewAppBox.Text);
        NewAppBox.Clear();
    }

    /// <summary>Opens the calibration tool for one knob, or brings it forward if it is already open.</summary>
    private void OpenCalibration(KnobViewModel knob)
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

    /// <summary>Brings the window back from the tray.</summary>
    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
}
