using System.Windows;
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

    /// <summary>Starts afresh with the knobs as they are now.</summary>
    public void Show(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        _guide.Show(viewModel.Knobs);
    }

    public bool IsRunning => _guide.IsRunning;

    /// <summary>Leaving the page breaks off a calibration that is not finished.</summary>
    public void Leave() => _guide.Cancel();

    /// <summary>Follows the knobs; the page calls it on its timer.</summary>
    public void Refresh()
    {
        if (_viewModel is null) return;
        // The cards were rebuilt (changes discarded, another number of knobs): the old ones no longer count.
        if (!_guide.Rows.Select(r => r.Knob).All(_viewModel.Knobs.Contains)) _guide.Show(_viewModel.Knobs);
        _guide.Refresh();
        ShowStep();
    }

    private void ShowStep()
    {
        (HeadingText.Text, StepText.Text, MainButton.Content) = _guide.Step switch
        {
            GuideStep.Ready => ("Calibrate all knobs", ReadyText(), "Start"),
            GuideStep.Finished => ("Done", LeftOutText() + "Press Save in the sidebar to keep it. To adjust a single knob, open One knob.", "Start again"),
            _ => _guide.Instructions("every knob"),
        };
        MainButton.IsEnabled = _guide.IsRunning || (_viewModel is { Connected: true } && _guide.Rows.Count > 0);
        CancelButton.Visibility = _guide.IsRunning ? Visibility.Visible : Visibility.Collapsed;
    }

    private string LeftOutText() => _guide.LeftOut.Count == 0 ? ""
        : $"Not turned all the way, so left as before: {string.Join(", ", _guide.LeftOut.Select(k => k.LongTitle))}. ";

    private string ReadyText() =>
        _viewModel is not { Connected: true } ? "The knob box is not connected."
        : _guide.Rows.Count == 0 ? "No knob follows the knob box, so there is nothing to calibrate."
        : "Three short steps for all knobs together. The volume follows while you turn.";

    private void Main_Click(object sender, RoutedEventArgs e) => _guide.Next();

    private void Cancel_Click(object sender, RoutedEventArgs e) => _guide.Cancel();
}
