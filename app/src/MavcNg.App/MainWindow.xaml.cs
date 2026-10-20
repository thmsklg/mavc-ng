using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using MavcNg.App.ViewModels;

namespace MavcNg.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel(Dispatcher);
        DataContext = _viewModel;
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Connected))
                StateDot.Fill = _viewModel.Connected ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2D, 0xD4, 0xBF)) : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xF8, 0x71, 0x71));
        };
        Closing += OnClosing;
        Closed += (_, _) => _viewModel.Dispose();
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
