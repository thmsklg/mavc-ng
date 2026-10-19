using System.Windows;
using MavcNg.App.ViewModels;

namespace MavcNg.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel(Dispatcher);
        Closed += (_, _) => (DataContext as IDisposable)?.Dispose();
    }
}
