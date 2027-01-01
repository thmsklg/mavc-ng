using System.Windows;
using System.Windows.Input;

namespace HouseStyle.Controls;

/// <summary>
/// The size of the whole app in percent, as UI.scaling() does on the web: Ctrl + wheel anywhere in the window,
/// Ctrl + plus and Ctrl + minus change it, Ctrl + 0 goes back to 100 %. The app draws and saves it: <c>set</c> gets the
/// new percent, puts it on the content as a LayoutTransform and may allow less than the range here.
/// </summary>
public static class Scaling
{
    public const int Smallest = 50, Largest = 200, Step = 10, Normal = 100;

    /// <summary>The app's size now, for what the kit shows outside the app's windows (Toasts).</summary>
    internal static Func<int> Current { get; private set; } = () => Normal;

    /// <summary>Call once for each window that is scaled.</summary>
    public static void Register(Window window, Func<int> get, Action<int> set)
    {
        Current = get;
        int rest = 0;   // part of a notch: fine wheels and touchpads send many small turns
        // The preview event reaches the window first, so neither a list nor a slider under the mouse moves as well.
        window.PreviewMouseWheel += (_, e) =>
        {
            if (e.Handled || Keyboard.Modifiers != ModifierKeys.Control) return;
            e.Handled = true;
            if (Math.Sign(e.Delta) != Math.Sign(rest)) rest = 0;
            rest += e.Delta;
            int notches = rest / Mouse.MouseWheelDeltaForOneLine;
            rest %= Mouse.MouseWheelDeltaForOneLine;
            if (notches != 0) set(Next(get(), notches));
        };
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Handled || Keyboard.Modifiers != ModifierKeys.Control) return;
            int? percent = e.Key switch
            {
                Key.D0 or Key.NumPad0 => Normal,
                Key.OemPlus or Key.Add => Next(get(), 1),
                Key.OemMinus or Key.Subtract => Next(get(), -1),
                _ => null,
            };
            if (percent is null) return;
            e.Handled = true;
            set(percent.Value);
        };
    }

    /// <summary>The size this many steps away, always a whole step: 105 goes up to 110 and down to 100.</summary>
    public static int Next(int percent, int steps)
    {
        int whole = steps > 0 ? percent / Step : (percent + Step - 1) / Step;
        return Math.Clamp((whole + steps) * Step, Smallest, Largest);
    }
}
