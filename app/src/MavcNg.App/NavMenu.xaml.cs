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

    public static readonly DependencyProperty HorizontalProperty = DependencyProperty.Register(
        nameof(Horizontal), typeof(bool), typeof(NavMenu), new PropertyMetadata(false, (d, _) => ((NavMenu)d).ApplyOrientation()));

    public NavMenu()
    {
        InitializeComponent();
    }

    /// <summary>True on a narrow page: the items sit side by side and wrap, above the content instead of beside it.</summary>
    public bool Horizontal { get => (bool)GetValue(HorizontalProperty); set => SetValue(HorizontalProperty, value); }

    private void ApplyOrientation()
    {
        Items.ItemsPanel = new System.Windows.Controls.ItemsPanelTemplate(new FrameworkElementFactory(Horizontal ? typeof(System.Windows.Controls.WrapPanel) : typeof(System.Windows.Controls.StackPanel)));
        // Side by side the entries need a gap between them, like the one below each entry.
        var gap = new Style(typeof(System.Windows.Controls.ContentPresenter));
        gap.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, 6, 0)));
        Items.ItemContainerStyle = Horizontal ? gap : null;
    }

    /// <summary>The items: one button each, drawn with ItemTemplate.</summary>
    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

    public DataTemplate? ItemTemplate { get => (DataTemplate?)GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }

    /// <summary>Shown at the bottom of the menu, for example the New preset button.</summary>
    public object? Footer { get => GetValue(FooterProperty); set => SetValue(FooterProperty, value); }
}
