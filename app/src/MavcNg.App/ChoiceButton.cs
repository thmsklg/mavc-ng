using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;

// WinForms is imported implicitly; these names exist in both libraries.
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Path = System.Windows.Shapes.Path;

namespace MavcNg.App;

/// <summary>
/// A settings choice. It shows the current choice with a chevron; one click opens a menu of every option
/// with the current one ticked. Works like the target picker, so it opens on the first click.
/// </summary>
public sealed class ChoiceButton : Button
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable), typeof(ChoiceButton), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty SelectedItemProperty = DependencyProperty.Register(
        nameof(SelectedItem), typeof(object), typeof(ChoiceButton),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnChanged));

    public static readonly DependencyProperty SelectedValueProperty = DependencyProperty.Register(
        nameof(SelectedValue), typeof(object), typeof(ChoiceButton),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnChanged));

    public static readonly DependencyProperty DisplayMemberPathProperty = DependencyProperty.Register(
        nameof(DisplayMemberPath), typeof(string), typeof(ChoiceButton), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty SelectedValuePathProperty = DependencyProperty.Register(
        nameof(SelectedValuePath), typeof(string), typeof(ChoiceButton), new PropertyMetadata(null, OnChanged));

    public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
    public object? SelectedValue { get => GetValue(SelectedValueProperty); set => SetValue(SelectedValueProperty, value); }
    public string? DisplayMemberPath { get => (string?)GetValue(DisplayMemberPathProperty); set => SetValue(DisplayMemberPathProperty, value); }
    public string? SelectedValuePath { get => (string?)GetValue(SelectedValuePathProperty); set => SetValue(SelectedValuePathProperty, value); }

    private readonly TextBlock _label = new() { VerticalAlignment = System.Windows.VerticalAlignment.Center };
    private readonly System.Windows.Shapes.Ellipse _swatch = new() { Width = 12, Height = 12, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = System.Windows.VerticalAlignment.Center, Visibility = Visibility.Collapsed };


    private readonly System.Windows.Controls.Image _picture = Dropdown.PictureBox(null);

    // Swatches and pictures follow the theme. Every theme or accent change brings a new brush, which refreshes the button.
    private static readonly DependencyProperty ThemeProperty = DependencyProperty.Register(
        "Theme", typeof(System.Windows.Media.Brush), typeof(ChoiceButton), new PropertyMetadata(null, OnChanged));

    public ChoiceButton()
    {
        HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left;
        Padding = new Thickness(12, 0, 12, 0);   // the shared button has a fixed height: vertical padding would clip the text
        HouseStyle.Themes.Press.SetSize(this, 1);        // a dropdown stays still when pressed
        Content = BuildContent();
        SetResourceReference(ThemeProperty, "BrushAccent");
        Click += (_, _) => { if (!Dropdown.ConsumeClosingPress()) ShowMenu(); };
    }

    private UIElement BuildContent()
    {
        var chevron = new Path
        {
            Data = System.Windows.Media.Geometry.Parse("M0,0 L4,4 L8,0"),
            StrokeThickness = 1.5,
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = System.Windows.VerticalAlignment.Center
        };
        chevron.SetResourceReference(Shape.StrokeProperty, "BrushMuted");
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        row.Children.Add(_swatch);
        row.Children.Add(_picture);
        row.Children.Add(_label);
        row.Children.Add(chevron);
        return row;
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((ChoiceButton)d).Refresh();

    private void Refresh()
    {
        object? current = CurrentItem();
        _label.Text = current is null ? "Select..." : Label(current);
        var swatch = Swatch(current);
        _swatch.Fill = swatch;
        _swatch.Visibility = swatch is null ? Visibility.Collapsed : Visibility.Visible;
        _picture.Source = Picture(current);
        _picture.Visibility = _picture.Source is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>The colour dot shown for an option that has a Swatch, such as an accent.</summary>
    private static System.Windows.Media.Brush? Swatch(object? item) => item is null ? null : Property(item, "Swatch") as System.Windows.Media.Brush;

    /// <summary>The picture shown for an option that has one, such as a logo.</summary>
    private static System.Windows.Media.ImageSource? Picture(object? item) => item is null ? null : Property(item, "Picture") as System.Windows.Media.ImageSource;

    /// <summary>The selected option: the item itself, or the option whose value matches SelectedValue.</summary>
    private object? CurrentItem()
    {
        if (SelectedItem is not null) return SelectedItem;
        if (SelectedValue is null || ItemsSource is null) return null;
        foreach (var option in ItemsSource)
            if (Equals(Value(option), SelectedValue)) return option;
        return null;
    }

    private string Label(object? item) => item is null ? "" : Property(item, DisplayMemberPath)?.ToString() ?? item.ToString() ?? "";

    private object? Value(object item) => SelectedValuePath is null ? item : Property(item, SelectedValuePath);

    private static object? Property(object item, string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        return item.GetType().GetProperty(path)?.GetValue(item);
    }



    /// <summary>Text at the right edge of an option's row, read again on every <see cref="Dropdown.UpdateLive"/>, such as a live value.</summary>
    public Func<object, string>? Detail { get; set; }

    /// <summary>Whether an option's detail is drawn in the accent colour.</summary>
    public Func<object, bool>? DetailHot { get; set; }

    /// <summary>Raised when the menu opens and when it closes again.</summary>
    public event Action? MenuOpened;

    public event Action? MenuClosed;

    private void ShowMenu()
    {
        if (ItemsSource is null) return;
        Dropdown.Show(this, BuildRows, onClosed: () => MenuClosed?.Invoke());
        MenuOpened?.Invoke();
    }

    private IEnumerable<DropdownRow> BuildRows()
    {
        object? current = CurrentItem();
        var rows = new List<DropdownRow>();
        if (ItemsSource is null) return rows;
        foreach (object option in ItemsSource)
        {
            object choice = option;
            rows.Add(new DropdownRow(Label(choice), ReferenceEquals(choice, current), Swatch(choice), () => Choose(choice))
            {
                Picture = Picture(choice),
                Detail = Detail is null ? null : () => Detail(choice),
                Hot = DetailHot is null ? null : () => DetailHot(choice),
            });
        }
        return rows;
    }
    private void Choose(object choice)
    {
        SelectedItem = choice;
        if (SelectedValuePath is not null) SelectedValue = Value(choice);
        Refresh();
    }
}
