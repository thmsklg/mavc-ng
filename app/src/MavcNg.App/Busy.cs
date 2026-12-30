using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
// Explicit names: an app that also uses WinForms has these twice
using Button = System.Windows.Controls.Button;
using Point = System.Windows.Point;

namespace HouseStyle.Controls;

/// <summary>
/// A button's icon spins while its work runs and always finishes its turn, as UI.busy() does on the web.
/// Quick work still gets one full turn, so a click always shows. Clicks are ignored meanwhile.
/// </summary>
public static class Busy
{
    private static readonly DependencyProperty RunningProperty =
        DependencyProperty.RegisterAttached("Running", typeof(bool), typeof(Busy), new PropertyMetadata(false));

    public static async Task Run(Button button, Func<Task> work)
    {
        if ((bool)button.GetValue(RunningProperty)) return;
        button.SetValue(RunningProperty, true);
        try
        {
            Task job = work();
            if (Icon(button) is { } icon)
            {
                do await Turn(icon);
                while (!job.IsCompleted);
            }
            await job;
        }
        finally
        {
            button.SetValue(RunningProperty, false);
        }
    }

    /// <summary>One full turn. Slower when Windows is set to show no animations.</summary>
    private static Task Turn(FrameworkElement icon)
    {
        var done = new TaskCompletionSource();
        var rotate = new RotateTransform();
        icon.RenderTransformOrigin = new Point(0.5, 0.5);
        icon.RenderTransform = rotate;
        var turn = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(SystemParameters.ClientAreaAnimation ? 0.5 : 2)) { FillBehavior = FillBehavior.Stop };
        turn.Completed += (_, _) => done.TrySetResult();
        rotate.BeginAnimation(RotateTransform.AngleProperty, turn);
        return done.Task;
    }

    /// <summary>What the button shows inside its frame; only that turns, never the frame.</summary>
    private static ContentPresenter? Icon(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ContentPresenter ?? Icon(child)) is { } found) return found;
        }
        return null;
    }
}
