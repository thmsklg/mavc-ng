using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MavcNg.App.Themes;

// WinForms is imported implicitly; these names exist in both libraries.
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

/// <summary>
/// Picks one colour: a swatch, hex text to type or paste (#RRGGBB) and the Windows colour dialog.
/// Text that is not a colour is ignored and the last good colour comes back. With <see cref="EmptyText"/> set, the
/// colour may also be empty, which means "use the default" (shown with that word and the accent in the swatch).
/// </summary>
public partial class ColorField : UserControl
{
    public static readonly DependencyProperty HexProperty = DependencyProperty.Register(nameof(Hex), typeof(string), typeof(ColorField),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((ColorField)d).Refresh()));

    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(nameof(EmptyText), typeof(string), typeof(ColorField),
        new PropertyMetadata(null, (d, _) => ((ColorField)d).Refresh()));

    public static readonly DependencyProperty EmptyButtonProperty = DependencyProperty.Register(nameof(EmptyButton), typeof(string), typeof(ColorField),
        new PropertyMetadata("Default", (d, _) => ((ColorField)d).Refresh()));

    /// <summary>The colour as #RRGGBB, or empty for the default (only when <see cref="EmptyText"/> is set).</summary>
    public string Hex { get => (string)GetValue(HexProperty); set => SetValue(HexProperty, value); }

    /// <summary>What the empty field says ("Accent"). Null means the colour can never be empty.</summary>
    public string? EmptyText { get => (string?)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

    /// <summary>The label of the button that goes back to the default.</summary>
    public string EmptyButton { get => (string)GetValue(EmptyButtonProperty); set => SetValue(EmptyButtonProperty, value); }

    public ColorField()
    {
        InitializeComponent();
        Refresh();
    }

    /// <summary>Puts the box, the swatch and the default button right for the current colour.</summary>
    private void Refresh()
    {
        if (HexBox is null) return;
        bool empty = string.IsNullOrEmpty(Hex);
        HexBox.Text = Hex ?? "";
        HexBox.Tag = EmptyText ?? "#RRGGBB";
        EmptyButtonControl.Content = EmptyButton;
        EmptyButtonControl.Visibility = EmptyText is not null && !empty ? Visibility.Visible : Visibility.Collapsed;
        if (empty && EmptyText is not null)
            Swatch.SetResourceReference(Border.BackgroundProperty, "BrushAccent");
        else
            Swatch.Background = new SolidColorBrush(OverlayCard.ParseColour(Hex, Colors.Transparent));
    }

    private void Commit()
    {
        string text = HexBox.Text.Trim();
        if (text.Length == 0 && EmptyText is not null) Hex = "";
        else if (ThemePalettes.NormalHex(text) is { } hex) Hex = hex;
        Refresh();   // text that is not a colour goes back to the last good one
    }

    private void Hex_LostFocus(object sender, RoutedEventArgs e) => Commit();

    private void Hex_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Refresh(); e.Handled = true; }
    }

    private void Empty_Click(object sender, RoutedEventArgs e) { Hex = ""; Refresh(); }

    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        Color start = OverlayCard.ParseColour(Hex, Colors.White);
        using var dialog = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = System.Drawing.Color.FromArgb(start.R, start.G, start.B),
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            Hex = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            Refresh();
        }
    }
}
