using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace MavcNg.App;

/// <summary>
/// Global hotkeys for the volume presets. They work while MAVC-NG is in the background, which is the point:
/// you press them in the game, not in this window.
/// </summary>
public sealed class HotkeyHost : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001, ModControl = 0x0002, ModShift = 0x0004, ModWin = 0x0008, ModNoRepeat = 0x4000;

    private readonly HwndSource _source;
    private readonly Action<int> _onPressed;
    private readonly List<int> _ids = new();

    public HotkeyHost(Window window, Action<int> onPressed)
    {
        _onPressed = onPressed;
        _source = (HwndSource)PresentationSource.FromVisual(window)
            ?? throw new InvalidOperationException("The window has no handle yet.");
        _source.AddHook(WndProc);
    }

    /// <summary>
    /// Registers one hotkey per gesture. The callback receives the index of the gesture that was pressed.
    /// Gestures that cannot be parsed, or are already taken by another program, are skipped.
    /// </summary>
    public void Register(IReadOnlyList<string> gestures)
    {
        UnregisterAll();
        for (int i = 0; i < gestures.Count; i++)
        {
            if (!TryParse(gestures[i], out uint modifiers, out uint key)) continue;
            bool ok = RegisterHotKey(_source.Handle, i, modifiers | ModNoRepeat, key);
            Services.MixerLog.Throttled($"hotkey{i}", $"hotkey {gestures[i]} for preset {i + 1}: {(ok ? "registered" : "failed, the key may be taken by another program")}", TimeSpan.Zero);
            if (ok) _ids.Add(i);
        }
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.RemoveHook(WndProc);
    }

    private void UnregisterAll()
    {
        foreach (int id in _ids) UnregisterHotKey(_source.Handle, id);
        _ids.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            _onPressed(wParam.ToInt32());
            handled = true;
        }
        return IntPtr.Zero;
    }

    /// <summary>Reads a gesture such as Ctrl+Alt+B into the modifier flags and the virtual key code.</summary>
    public static bool TryParse(string gesture, out uint modifiers, out uint key)
    {
        modifiers = 0;
        key = 0;
        string[] parts = gesture.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl": modifiers |= ModControl; break;
                case "alt": modifiers |= ModAlt; break;
                case "shift": modifiers |= ModShift; break;
                case "win": modifiers |= ModWin; break;
                default: return false;
            }
        }
        if (!Enum.TryParse(parts[^1], true, out Key k) || k == Key.None) return false;
        key = (uint)KeyInterop.VirtualKeyFromKey(k);
        return key != 0;
    }

    /// <summary>
    /// Builds a gesture such as Ctrl+Alt+B from a key press and the modifiers held with it. Null for modifier keys alone,
    /// and for a combination that would block normal typing (see below).
    /// </summary>
    public static string? FromKey(Key pressed, ModifierKeys modifiers)
    {
        Key key = pressed == Key.System ? Key.None : pressed;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None)
            return null;
        if (key == Key.Tab && modifiers == ModifierKeys.None) return null;   // Tab keeps moving the focus
        if (BlocksTyping(key, modifiers)) return null;

        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    /// <summary>
    /// A gesture as the person reads it on their keyboard: "Alt+Oem5" becomes "Alt+^" on a German layout, "Ctrl+D1"
    /// becomes "Ctrl+1". Only for showing; the settings keep the key's own name.
    /// </summary>
    public static string Readable(string gesture)
    {
        int cut = gesture.LastIndexOf('+');
        string name = gesture[(cut + 1)..];
        return Enum.TryParse(name, out Key key) ? gesture[..(cut + 1)] + KeyLabel(key) : gesture;
    }

    private static string KeyLabel(Key key)
    {
        switch (key)
        {
            case Key.Enter: return "Enter";
            case Key.Back: return "Backspace";
            case Key.PageUp: return "Page Up";
            case Key.PageDown: return "Page Down";
            case Key.CapsLock: return "Caps Lock";
            case Key.PrintScreen: return "Print Screen";
            case >= Key.D0 and <= Key.D9: return ((char)('0' + (key - Key.D0))).ToString();
            case >= Key.NumPad0 and <= Key.NumPad9: return $"Num {key - Key.NumPad0}";
            case >= Key.Oem1 and <= Key.Oem102:
                // The character printed on that key in the current layout. The top bit marks a dead key, such as ^.
                char c = (char)(MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0x7FFF);
                return c > ' ' ? char.ToUpper(c).ToString() : key.ToString();
            default: return key.ToString();
        }
    }

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    /// <summary>
    /// True for a combination that would block normal typing in every other program, because a global hotkey takes its
    /// keys away from them: a letter, digit, symbol or Space with only Shift or nothing, such as Shift+Q (every capital Q).
    /// Those need Ctrl, Alt or Win as well. Function keys and the like may be used alone.
    /// </summary>
    public static bool BlocksTyping(Key key, ModifierKeys modifiers)
    {
        bool typingKey = key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or >= Key.NumPad0 and <= Key.NumPad9
            or Key.Space or Key.Enter or Key.Back or (>= Key.Oem1 and <= Key.Oem102);
        return typingKey && (modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0;
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
