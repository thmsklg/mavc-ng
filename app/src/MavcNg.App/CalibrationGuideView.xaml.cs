using System.Windows;
using MavcNg.App.Helpers;
using MavcNg.App.ViewModels;

namespace MavcNg.App;

/// <summary>The guided calibration of all knobs: one main button, and a line that says what to do now.</summary>
public partial class CalibrationGuideView : System.Windows.Controls.UserControl
{
    private readonly CalibrationGuide _guide = new();
    private MainViewModel? _viewModel;

    public CalibrationGuideView()
    {
        InitializeComponent();
        DataContext = _guide;
        _guide.PropertyChanged += (_, _) => ShowStep();
    }

    /// <summary>Cancelled, or closed after the last step.</summary>
    public event EventHandler? Closed;

    /// <summary>Starts the first step with the knobs there are now.</summary>
    public void Start(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        _guide.Show(viewModel.Knobs);
        _guide.Next();
    }

    /// <summary>Leaving the page breaks off a calibration that is not finished.</summary>
    public void Leave() => _guide.Cancel();

    /// <summary>Follows the knobs; the page calls it on its timer.</summary>
    public void Refresh()
    {
        if (_viewModel is null) return;
        // The cards were rebuilt (changes discarded, another number of knobs): the old ones no longer count.
        if (!_guide.Rows.Select(r => r.Knob).All(_viewModel.Knobs.Contains))
        {
            Close();
            return;
        }
        _guide.Refresh();
        ShowStep();
    }

    private void ShowStep()
    {
        (HeadingText.Text, StepText.Text, MainButton.Content) = _guide.Step switch
        {
            GuideStep.Finished => ("Done", LeftOutText() + "Press Save in the sidebar to keep it.", "Close"),
            _ => _guide.Instructions("every knob"),
        };
        Countdown.ShowLeft(_guide.CountdownLeft);
        CancelButton.Visibility = _guide.IsRunning ? Visibility.Visible : Visibility.Collapsed;
    }

    private string LeftOutText() => _guide.LeftOut.Count == 0 ? ""
        : $"Not turned all the way, so left as before: {string.Join(", ", _guide.LeftOut.Select(k => k.LongTitle))}. ";

    private void Main_Click(object sender, RoutedEventArgs e)
    {
        if (_guide.IsRunning) _guide.Next();
        else Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Close()
    {
        _guide.Cancel();
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
