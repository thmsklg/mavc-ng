using System;
using System.ComponentModel;
using System.Windows.Input;
// Explicit names: an app that also uses WinForms has these twice
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextBoxBase = System.Windows.Controls.Primitives.TextBoxBase;

namespace HouseStyle.Themes;

/// <summary>
/// Whether the focus ring shows: only while the user moves with Tab or the arrow keys. WPF by itself also shows it after any
/// other key, so the button clicked last got a ring after Alt+Tab or a shortcut. The rings in Theme.xaml bind to it.
/// </summary>
public static class KeyboardRing
{
    private static bool _shown, _watching;

    public static event EventHandler<PropertyChangedEventArgs>? StaticPropertyChanged;

    public static bool Shown
    {
        get => _shown;
        internal set
        {
            if (_shown == value) return;
            _shown = value;
            StaticPropertyChanged?.Invoke(null, new PropertyChangedEventArgs(nameof(Shown)));
        }
    }

    /// <summary>Called when the app sets its colours at the start, on the UI thread, so it knows the first Tab already. It sees every window and menu of the app.</summary>
    internal static void Watch()
    {
        if (_watching) return;
        _watching = true;
        InputManager.Current.PreProcessInput += (_, e) =>
        {
            switch (e.StagingItem.Input)
            {
                case KeyEventArgs key when key.RoutedEvent == Keyboard.PreviewKeyDownEvent && Moves(key.Key):
                    Shown = true;
                    break;
                case MouseButtonEventArgs mouse when mouse.RoutedEvent == Mouse.PreviewMouseDownEvent:
                // no focus at all: the user went to another app
                case KeyboardFocusChangedEventArgs { NewFocus: null } focus when focus.RoutedEvent == Keyboard.LostKeyboardFocusEvent:
                    Shown = false;
                    break;
            }
        };
    }

    // in a text field the arrow keys move the cursor, not the focus
    private static bool Moves(Key key) =>
        key == Key.Tab || key is Key.Left or Key.Right or Key.Up or Key.Down && Keyboard.FocusedElement is not TextBoxBase;
}
