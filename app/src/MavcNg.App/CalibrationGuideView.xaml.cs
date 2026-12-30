using System.Windows;
using MavcNg.App.ViewModels;

namespace MavcNg.App;

/// <summary>The guided calibration of all knobs: one main button, and a line that says what to do now.</summary>
public partial class CalibrationGuideView : System.Windows.Controls.UserControl
{
    private readonly CalibrationGuide _guide = new();
    private MainViewModel? _viewModel;
    private string _leftOut = "";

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
        _guide.Tick(DateTime.UtcNow);
        ShowStep();
    }

    private void ShowStep()
    {
        (HeadingText.Text, StepText.Text, MainButton.Content) = _guide.Step switch
        {
            GuideStep.Ends => ("Step 1 of 2: turn every knob all the way down and all the way up",
                "In any order. It goes on by itself once every knob is done.", "Next"),
            GuideStep.Middle => ("Step 2 of 2: point every knob at its middle",
                "Look at the knobs, not at the screen. Where they stand when you press the button becomes 50%.", "Set the middle"),
            GuideStep.Finished => ("Done", _leftOut + "Press Save in the sidebar to keep it. To adjust a single knob, open One knob.", "Start again"),
            _ => ("Calibrate all knobs", ReadyText(), "Start"),
        };
        MainButton.IsEnabled = _guide.Step switch
        {
            GuideStep.Ends => _guide.CanGoOn,
            GuideStep.Middle => true,
            _ => _viewModel is { Connected: true } && _guide.Rows.Count > 0,
        };
        MainButton.ToolTip = _guide.Step == GuideStep.Ends ? "Goes on without the knobs that are not done" : null;
        SkipButton.Visibility = _guide.Step == GuideStep.Middle ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Visibility = _guide.IsRunning ? Visibility.Visible : Visibility.Collapsed;
    }

    private string ReadyText() =>
        _viewModel is not { Connected: true } ? "The knob box is not connected."
        : _guide.Rows.Count == 0 ? "No knob follows the knob box, so there is nothing to calibrate."
        : "Two short steps for all knobs together. The volume follows while you turn.";

    private void Main_Click(object sender, RoutedEventArgs e)
    {
        switch (_guide.Step)
        {
            case GuideStep.Ends:
                _guide.GoOn();
                break;
            case GuideStep.Middle:
                Finish(_guide.SetMiddles());
                break;
            default:
                _guide.Show(_viewModel!.Knobs);   // all of them again, also those left out last time
                _guide.Start();
                break;
        }
    }

    private void Finish(IReadOnlyList<KnobViewModel> leftOut)
    {
        _leftOut = leftOut.Count == 0 ? "" : $"Too far from the middle, so left as before: {string.Join(", ", leftOut.Select(k => k.LongTitle))}. ";
        ShowStep();
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        _guide.SkipMiddles();
        Finish(Array.Empty<KnobViewModel>());
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _guide.Cancel();
}
