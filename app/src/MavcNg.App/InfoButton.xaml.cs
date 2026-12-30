using System.Windows;
using System.Windows.Controls;
using ToolTip = System.Windows.Controls.ToolTip;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

/// <summary>
/// A small information icon. Hovering it, or tabbing to it, shows a longer explanation in a tip, so a setting can keep
/// its page tidy and still say what it does. Use it where a hint would be longer than one line.
/// </summary>
public partial class InfoButton : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(InfoButton),
        new PropertyMetadata("", (d, _) => ((InfoButton)d).ShowText()));

    /// <summary>The explanation, as full sentences.</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    public InfoButton()
    {
        InitializeComponent();
        ShowText();
    }

    private void ShowText()
    {
        if (Icon is null) return;
        if (string.IsNullOrWhiteSpace(Text))
        {
            Icon.ToolTip = null;
            return;
        }
        var text = new TextBlock { Text = Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 340, FontSize = 12.5 };
        text.SetResourceReference(TextBlock.ForegroundProperty, "BrushText");
        var tip = new Border { Padding = new Thickness(12, 10, 12, 10), BorderThickness = new Thickness(1), Child = text };
        tip.SetResourceReference(Border.CornerRadiusProperty, "RadiusPopup");
        tip.SetResourceReference(Border.BackgroundProperty, "BrushSurface");
        tip.SetResourceReference(Border.BorderBrushProperty, "BrushLine");
        Icon.ToolTip = new ToolTip { Content = tip, Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), HasDropShadow = false };
        System.Windows.Automation.AutomationProperties.SetHelpText(Icon, Text);
    }
}
