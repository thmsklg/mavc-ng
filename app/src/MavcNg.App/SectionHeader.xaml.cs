using System.Windows;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

/// <summary>A settings section's heading. With <see cref="Info"/> set, an info icon beside it shows the explanation.</summary>
public partial class SectionHeader : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(SectionHeader),
        new PropertyMetadata("", (d, e) => ((SectionHeader)d).TitleText.Text = (string)e.NewValue));

    public static readonly DependencyProperty InfoProperty = DependencyProperty.Register(nameof(Info), typeof(string), typeof(SectionHeader),
        new PropertyMetadata("", (d, e) =>
        {
            var header = (SectionHeader)d;
            string text = (string)e.NewValue;
            header.InfoIcon.Text = text;
            header.InfoIcon.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
        }));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>The explanation shown by the info icon; empty for none.</summary>
    public string Info { get => (string)GetValue(InfoProperty); set => SetValue(InfoProperty, value); }

    public SectionHeader() => InitializeComponent();
}
