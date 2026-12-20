using System.Windows;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

/// <summary>
/// The title of a group of settings sections, with a line under it. Use it to cut a long settings page into a few
/// chunks; the sections (<see cref="SectionHeader"/>) stay inside their group. Set <see cref="First"/> on the first
/// group of a page, which needs only a little space above it, under the page title.
/// </summary>
public partial class GroupHeader : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(GroupHeader),
        new PropertyMetadata("", (d, e) => ((GroupHeader)d).TitleText.Text = (string)e.NewValue));

    public static readonly DependencyProperty FirstProperty = DependencyProperty.Register(nameof(First), typeof(bool), typeof(GroupHeader),
        new PropertyMetadata(false, (d, e) => ((GroupHeader)d).Frame.Margin = (bool)e.NewValue ? new Thickness(0, 16, 0, 0) : new Thickness(0, 40, 0, 0)));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>The first group on a page: no space above.</summary>
    public bool First { get => (bool)GetValue(FirstProperty); set => SetValue(FirstProperty, value); }

    public GroupHeader() => InitializeComponent();
}
