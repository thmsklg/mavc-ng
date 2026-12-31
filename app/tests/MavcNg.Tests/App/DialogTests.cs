using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using HouseStyle.Controls;

namespace MavcNg.Tests.App;

/// <summary>The app's own question box (Kit/Dialog.cs): what each way of leaving it answers.</summary>
public class DialogTests
{
    /// <summary>Opens the save question over a window, does <paramref name="act"/> to it, and returns the answer.</summary>
    private static string? Answer(Action<Dialog> act)
    {
        string? answer = "not answered";
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var quiet = new NoFocus();
                const double width = 500;
                // Left of every screen, however many there are and however wide
                var owner = new Window { Width = width, Height = 400, Left = SystemParameters.VirtualScreenLeft - 2 * width, Top = 0, ShowInTaskbar = false, ShowActivated = false };
                owner.Show();
                owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
                {
                    var dialog = owner.OwnedWindows.OfType<Dialog>().Single();
                    try { act(dialog); }
                    catch (Exception ex) { error = ex; }
                    finally { dialog.Close(); }
                });
                answer = Dialog.Show(owner, "Save your changes?", "Some changes are not saved yet.",
                    new("Cancel", null), new("Discard", "discard"), new("Save", "save", DialogKind.Primary));
                owner.Close();
            }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "the dialog did not close");
        Assert.Null(error);
        return answer;
    }

    private static IEnumerable<T> Inside<T>(DependencyObject parent) =>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(c => Inside<T>(c)).Concat(LogicalTreeHelper.GetChildren(parent).OfType<T>());

    private static Border Scrim(Dialog dialog) => ((Grid)dialog.Content).Children.OfType<Border>().Single();

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "discard")]
    [InlineData(2, "save")]
    public void A_button_gives_its_answer(int index, string? expected) =>
        Assert.Equal(expected, Answer(d => Inside<Button>(d).ElementAt(index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));

    [Fact]
    public void A_click_outside_cancels()
    {
        bool closed = false;
        string? answer = Answer(d =>
        {
            d.Closed += (_, _) => closed = true;
            Scrim(d).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
            Assert.True(closed);
        });
        Assert.Null(answer);
    }

    [Fact]
    public void Esc_cancels()
    {
        bool closed = false;
        string? answer = Answer(d =>
        {
            d.Closed += (_, _) => closed = true;
            d.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(d)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Assert.True(closed);
        });
        Assert.Null(answer);
    }

    [Fact]
    public void Enter_is_for_the_last_button_only() =>
        Assert.Null(Answer(d => Assert.Equal(new[] { false, false, true }, Inside<Button>(d).Select(b => b.IsDefault))));

    [Fact]
    public void It_covers_the_window_it_belongs_to() =>
        Assert.Null(Answer(d =>
        {
            Assert.InRange(d.ActualWidth, d.Owner.ActualWidth - 20, d.Owner.ActualWidth + 1);
            Assert.InRange(d.ActualHeight, d.Owner.ActualHeight - 20, d.Owner.ActualHeight + 1);
        }));
}
