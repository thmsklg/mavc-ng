using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Border = System.Windows.Controls.Border;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Grid = System.Windows.Controls.Grid;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using StackPanel = System.Windows.Controls.StackPanel;
using TextBlock = System.Windows.Controls.TextBlock;

namespace HouseStyle.Controls;

/// <summary>How a dialog button looks: an ordinary button, the main action, or one that ends or deletes something.</summary>
public enum DialogKind { Normal, Primary, Danger }

/// <summary>One button of a <see cref="Dialog"/>. <paramref name="Value"/> null is the one that cancels.</summary>
public sealed record DialogAction(string Label, string? Value, DialogKind Kind = DialogKind.Normal);

/// <summary>
/// A question in the app's own look, instead of a Windows message box: a raised card in the middle of the window it
/// belongs to, which is dimmed behind it. The last action is the default (Enter); Esc and a click outside cancel. With no
/// window to belong to (null, hidden or minimised) the card stands in the middle of the screen.
/// Title: a short question ("Save your changes?"). Buttons: what they do ("Save", "Discard"), never Yes and No.
/// </summary>
public sealed class Dialog : Window
{
    const double ShadowRoom = 44;
    string? _answer;

    /// <summary>Asks and waits. Returns the chosen action's value, or null when cancelled.</summary>
    public static string? Show(Window? owner, string title, string text, params DialogAction[] actions)
    {
        var dialog = new Dialog(owner, title, text, actions);
        dialog.ShowDialog();
        return dialog._answer;
    }

    /// <summary>Confirms something that cannot simply be undone, with a red button. True when confirmed.</summary>
    public static bool Ask(Window? owner, string title, string text, string okLabel) =>
        Show(owner, title, text, new("Cancel", null), new(okLabel, "ok", DialogKind.Danger)) is not null;

    /// <summary>Says something the user has to know before going on. One OK button.</summary>
    public static void Tell(Window? owner, string title, string text) => Show(owner, title, text, new DialogAction("OK", null));

    Dialog(Window? owner, string title, string text, DialogAction[] actions)
    {
        Title = title;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        UseLayoutRounding = true;

        var heading = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var body = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
        body.SetResourceReference(TextBlock.ForegroundProperty, "BrushMuted");
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        foreach (var action in actions) row.Children.Add(ActionButton(action, isDefault: action == actions[^1], first: row.Children.Count == 0));
        var content = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        content.Children.Add(heading);
        if (text.Length > 0) content.Children.Add(body);
        content.Children.Add(row);

        // Shadow on a shape of its own behind the card: a DropShadowEffect on the card would turn its text into a bitmap.
        var shadow = new Border { Effect = new DropShadowEffect { BlurRadius = 32, ShadowDepth = 12, Direction = 270, Opacity = 0.25, Color = Colors.Black } };
        shadow.SetResourceReference(Border.BackgroundProperty, "BrushRaised");
        shadow.SetResourceReference(Border.CornerRadiusProperty, "RadiusPopup");
        var card = new Border { BorderThickness = new Thickness(1), Child = content };
        card.SetResourceReference(Border.BackgroundProperty, "BrushRaised");
        card.SetResourceReference(Border.CornerRadiusProperty, "RadiusPopup");
        card.SetResourceReference(Border.BorderBrushProperty, "BrushLine");
        var box = new Grid { MinWidth = 340, MaxWidth = 440, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        box.Children.Add(shadow);
        box.Children.Add(card);

        var root = new Grid();
        if (owner is { IsVisible: true } && owner.WindowState != WindowState.Minimized && new WindowInteropHelper(owner).Handle != IntPtr.Zero)
        {
            Owner = owner;
            root.Children.Add(Scrim(owner));
            CoverOwner(owner);
        }
        else
        {
            box.Margin = new Thickness(ShadowRoom);
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true; // nothing else of the app is on screen to find it by
            Topmost = true;
        }
        root.Children.Add(box);
        Content = root;

        // The default button has the focus but no ring at first: its colour and the Enter hint already say it. The ring
        // comes with the first Tab or arrow key, when it is needed to see where the focus goes.
        var defaultButton = (Button)row.Children[^1];
        defaultButton.FocusVisualStyle = null;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down) defaultButton.ClearValue(FocusVisualStyleProperty);
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
        };
        Loaded += (_, _) =>
        {
            Activate();
            defaultButton.Focus();
        };
    }

    /// <summary>Dims the window behind. A click on it cancels, like Esc.</summary>
    Border Scrim(Window owner)
    {
        // Darker over a dark app, as in web/tokens.css (--scrim). The corners follow the rounded ones Windows 11 gives a window.
        bool dark = owner.TryFindResource("BrushBackground") is not SolidColorBrush b || b.Color.R + b.Color.G + b.Color.B < 384;
        var scrim = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(dark ? (byte)0xB3 : (byte)0x66, 0, 0, 0)),
            CornerRadius = new CornerRadius(owner.WindowState == WindowState.Maximized ? 0 : 8),
        };
        scrim.MouseLeftButtonDown += (_, _) => Close();
        return scrim;
    }

    /// <summary>
    /// Lies exactly over the owner, in screen pixels: right on every display scaling, and for a maximised window, whose
    /// Left and Top still hold its restored place. Set twice, because Windows may resize the window when the first move
    /// takes it to a display with another scaling.
    /// </summary>
    void CoverOwner(Window owner)
    {
        const int extendedFrameBounds = 9; // what can be seen, without the invisible resize border around it
        const uint noZOrderNoActivate = 0x0014;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SourceInitialized += (_, _) =>
        {
            nint handle = new WindowInteropHelper(owner).Handle, self = new WindowInteropHelper(this).Handle;
            if (DwmGetWindowAttribute(handle, extendedFrameBounds, out var r, 16) != 0) GetWindowRect(handle, out r);
            for (int i = 0; i < 2; i++) SetWindowPos(self, 0, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, noZOrderNoActivate);
        };
    }

    Button ActionButton(DialogAction action, bool isDefault, bool first)
    {
        var label = new StackPanel { Orientation = Orientation.Horizontal, Height = 18, HorizontalAlignment = HorizontalAlignment.Center };
        label.Children.Add(new TextBlock { Text = action.Label, VerticalAlignment = VerticalAlignment.Center });
        if (isDefault || action.Value is null) label.Children.Add(Kbd(isDefault ? "Enter" : "Esc"));
        var button = new Button { Content = label, MinWidth = 76, IsDefault = isDefault, Margin = new Thickness(first ? 0 : 8, 0, 0, 0) };
        button.SetResourceReference(StyleProperty, action.Kind switch
        {
            DialogKind.Primary => "PrimaryButton",
            DialogKind.Danger => "DangerButton",
            _ => "ButtonBase",
        });
        AutomationProperties.SetName(button, action.Label);
        button.Click += (_, _) =>
        {
            _answer = action.Value;
            Close();
        };
        return button;
    }

    /// <summary>A keyboard key, as the web kit's kbd.</summary>
    static Border Kbd(string key)
    {
        var text = new TextBlock { Text = key, FontSize = 11, FontWeight = FontWeights.SemiBold, LineHeight = 16, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
        text.SetResourceReference(TextBlock.ForegroundProperty, "BrushMuted");
        var chip = new Border { Child = text, Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(8, 0, 0, 0), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
        chip.SetResourceReference(Border.CornerRadiusProperty, "RadiusChip");
        chip.SetResourceReference(Border.BackgroundProperty, "BrushBackground");
        chip.SetResourceReference(Border.BorderBrushProperty, "BrushLine");
        return chip;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct NativeRect { public int Left, Top, Right, Bottom; }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(nint window, int attribute, out NativeRect value, int size);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetWindowRect(nint window, out NativeRect rect);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
