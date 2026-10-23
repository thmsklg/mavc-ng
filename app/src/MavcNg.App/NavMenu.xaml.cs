using System.Collections;
using System.Windows;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

public partial class NavMenu : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(NavMenu));

    public static readonly DependencyProperty ItemTemplateProperty = DependencyProperty.Register(
        nameof(ItemTemplate), typeof(DataTemplate), typeof(NavMenu));

    public static readonly DependencyProperty FooterProperty = DependencyProperty.Register(
        nameof(Footer), typeof(object), typeof(NavMenu));

    public NavMenu()
    {
        InitializeComponent();
    }

    /// <summary>The items: one button each, drawn with ItemTemplate.</summary>
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

    public DataTemplate? ItemTemplate { get => (DataTemplate?)GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }

    /// <summary>Shown at the bottom of the menu, for example the New preset button.</summary>
    public object? Footer { get => GetValue(FooterProperty); set => SetValue(FooterProperty, value); }

    /// <summary>Raised by the Back button, which leaves the view.</summary>
    public event RoutedEventHandler? BackClick;

    private void Back_Click(object sender, RoutedEventArgs e) => BackClick?.Invoke(this, e);
}
