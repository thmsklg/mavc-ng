using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
            _overlay.ShowLevel(e.Knob + 1, e.Level, _viewModel.OverlayCorner, _viewModel.OverlayStyle, _viewModel.OverlayHideSeconds,
                _viewModel.OverlayNeedle, _viewModel.OverlayNumber, _viewModel.OverlayIndicator, _viewModel.OverlayBackground, _viewModel.OverlayClickable, _viewModel.OverlaySize, _viewModel.OverlayOpacity);
        };

        _overlay.Clicked += () => ShowFromTray();
        _viewModel.PropertyChanged += OnViewModelChanged;
        _overlay.Clicked += () => ShowFromTray();
        _viewModel.PropertyChanged += OnViewModelChanged;
        // Fit the window to its content once it has loaded, so no empty area is left below the cards.
        Loaded += (_, _) =>
        {
            SizeToContent = SizeToContent.Manual;
            Height = double.NaN;
            SizeToContent = SizeToContent.Height;
            // Never shorter than the cards: squashing the window must not cut them off.
            UpdateLayout();
            var content = (FrameworkElement)Content;
            content.Measure(new System.Windows.Size(ActualWidth, double.PositiveInfinity));
            double frame = ActualHeight - content.ActualHeight;   // title bar and borders
            MinHeight = Math.Max(390, content.DesiredSize.Height + frame);
            SizeToContent = SizeToContent.Manual;
            Height = Math.Max(Height, MinHeight);
        };
        // Open at exactly the size the content needs, and never smaller than that.
        Loaded += (_, _) => FitToContent();
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _calibration?.Close();
            _overlay.Close();
            _viewModel.Dispose();
        };
    }

    /// <summary>The settings drawer is shown or hidden by the view model's SettingsOpen flag.</summary>
    /// <summary>Sizes the window to its content: the smallest size that shows everything, opened at that size.</summary>
    private void FitToContent()
    {
        if (Content is not FrameworkElement content) return;
        content.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var need = content.DesiredSize;
        UpdateLayout();
        double chromeW = ActualWidth - content.ActualWidth;      // window borders
        double chromeH = ActualHeight - content.ActualHeight;    // title bar and borders

        SizeToContent = SizeToContent.Manual;
        MinWidth = need.Width + chromeW;
        MinHeight = need.Height + chromeH;
        Width = MinWidth;
        Height = MinHeight;

        // Centred on the main screen, near the top, so it never opens off-screen.
        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + 60;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SettingsOpen))
        {
            SettingsLayer.Visibility = _viewModel.SettingsOpen ? Visibility.Visible : Visibility.Collapsed;
            if (!_viewModel.SettingsOpen) ShowSettingsPage("main");
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => _viewModel.SettingsOpen = true;

    private void SettingsClose_Click(object sender, RoutedEventArgs e) => _viewModel.SettingsOpen = false;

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

    private void OpenOverlayPage_Click(object sender, RoutedEventArgs e) => ShowSettingsPage("overlay");

    private void BackToMain_Click(object sender, RoutedEventArgs e) => ShowSettingsPage("main");

    /// <summary>Slides between the main settings page and a sub-page inside the drawer.</summary>
    private void ShowSettingsPage(string page)
    {
        MainPage.Visibility = page == "main" ? Visibility.Visible : Visibility.Collapsed;
        OverlayPage.Visibility = page == "overlay" ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A click on the dimmed area outside the drawer closes it.</summary>
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        if (_viewModel.SettingsOpen && IsOutsideDrawer(e))
            _viewModel.SettingsOpen = false;
    }

    private bool IsOutsideDrawer(MouseButtonEventArgs e)
    {
        if (Drawer.ActualWidth <= 0) return false;
        var point = e.GetPosition(Drawer);
        return point.X < 0 || point.Y < 0 || point.X > Drawer.ActualWidth || point.Y > Drawer.ActualHeight;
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
