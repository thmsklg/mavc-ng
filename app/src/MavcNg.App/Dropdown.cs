using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using ScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility;

namespace MavcNg.App;

/// <summary>One line of a dropdown. A row with no Pick is a separator line, or a group label when it has text.</summary>
public sealed record DropdownRow(string Text, bool Checked, Brush? Swatch, Action? Pick, bool KeepOpen = false)
{
    /// <summary>A small picture before the text, such as a logo.</summary>
    public System.Windows.Media.ImageSource? Picture { get; init; }

    /// <summary>Another name the search also finds, such as the program's name of a game.</summary>
    public string Alias { get; init; } = "";

    /// <summary>Text at the right edge of the row that is read again on every <see cref="Dropdown.UpdateLive"/>, such as a live value.</summary>
    public Func<string>? Detail { get; init; }

    /// <summary>Whether the detail is drawn in the accent colour (something is happening there).</summary>
    public Func<bool>? Hot { get; init; }

    public static DropdownRow Separator { get; } = new(string.Empty, false, null, null);

    /// <summary>A small label above a group of rows, such as "Input".</summary>
    public static DropdownRow Header(string text) => new(text, false, null, null);

    public bool IsHeader => Pick is null && Text.Length > 0;
}

/// <summary>
/// The one dropdown used everywhere. It stays open until a press outside it or the window losing focus,
/// and it can rebuild its rows while open, so a refresh shows its results straight away.
/// </summary>
public static class Dropdown
{
    private static Popup? _open;
    private static FrameworkElement? _owner;
    private static Func<IEnumerable<DropdownRow>>? _build;
    private static bool _closedByLastPress;

    static Dropdown()
    {
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseDownEvent,
            new MouseButtonEventHandler(OnPress), handledEventsToo: true);
    }

    /// <summary>True when the last press closed an open dropdown. Reading it clears it.</summary>
    public static bool ConsumeClosingPress()
    {
        bool closed = _closedByLastPress;
        _closedByLastPress = false;
        return closed;
    }

    private static TextBox? _search;
    private static StackPanel? _rows;

    /// <summary>What is typed in the open dropdown's search box, or empty.</summary>
    public static string SearchText => _search?.Text.Trim() ?? "";

    /// <summary>
    /// Opens the dropdown under owner. build is called now and again whenever Rebuild runs.
    /// With searchable, a search box at the top filters the rows as you type; Enter picks the first match.
    /// </summary>
    public static void Show(FrameworkElement owner, Func<IEnumerable<DropdownRow>> build, bool searchable = false, Action? onClosed = null)
    {
        Close();
        _onClosed = onClosed;
        _owner = owner;
        _build = build;
        _open = new Popup
        {
            PlacementTarget = owner,
            Placement = PlacementMode.Bottom,
            StaysOpen = true,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.None,
        };

        var root = new StackPanel { MinWidth = Math.Max(owner.ActualWidth, 180) };
        if (searchable)
        {
            _search = new TextBox { Margin = new Thickness(6, 6, 6, 2), Tag = "Search", ToolTip = "Type to filter. Enter picks the first match." };
            _search.TextChanged += (_, _) => FillRows();
            _search.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { Close(); e.Handled = true; }
                else if (e.Key == Key.Enter) { PickFirst(); e.Handled = true; }
            };
            root.Children.Add(_search);
        }
        _rows = new StackPanel { Margin = new Thickness(4) };   // inside the scroll area, so it does not cut off a row's focus ring
        var scroller = new ScrollViewer { Content = _rows, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroller.SetResourceReference(HouseStyle.Controls.ScrollFade.ColourProperty, "BrushSurface");
        root.Children.Add(scroller);

        _open.Child = new Border
        {
            Background = (Brush)owner.FindResource("BrushSurface"),
            BorderBrush = (Brush)owner.FindResource("BrushLine"),
            BorderThickness = new Thickness(1),
            CornerRadius = (CornerRadius)owner.FindResource("RadiusPopup"),
            Margin = new Thickness(0, 4, 0, 0),
            Child = root,
        };
        HouseStyle.Themes.ThemeStyles.SetArea(_open.Child, "side");
        // A popup inherits the font of the element it opens from; an icon button would turn every row into boxes.
        System.Windows.Documents.TextElement.SetFontFamily(_open.Child, (System.Windows.Media.FontFamily)System.Windows.Application.Current.Resources["FontText"]);
        FillRows();
        _open.IsOpen = true;
        if (_search is not null)
            _search.Dispatcher.BeginInvoke(() => _search?.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>Redraws the open dropdown from its build function, if one is open.</summary>
    public static void Rebuild()
    {
        if (_open is { IsOpen: true }) FillRows();
    }

    /// <summary>
    /// The rows that match the search text. Separators and rows that keep the menu open always stay;
    /// a group label stays only while its group still has a row.
    /// </summary>
    private static IEnumerable<DropdownRow> VisibleRows()
    {
        if (_build is null) return Array.Empty<DropdownRow>();
        string filter = _search?.Text.Trim() ?? "";
        var rows = _build().Where(r => r.Pick is null || r.KeepOpen || filter.Length == 0
            || r.Text.Contains(filter, StringComparison.OrdinalIgnoreCase) || r.Alias.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
        return rows.Where((r, i) => !r.IsHeader || (i + 1 < rows.Count && rows[i + 1].Pick is not null && !rows[i + 1].KeepOpen));
    }

    private static void FillRows()
    {
        if (_rows is null) return;
        _rows.Children.Clear();
        _live.Clear();
        foreach (DropdownRow row in VisibleRows())
            _rows.Children.Add(row.IsHeader ? Header(row.Text) : row.Pick is null ? Line() : Entry(row));
        UpdateLive();   // at once, so the live values do not blink when the rows are drawn again
    }

    /// <summary>A group label: small, grey capitals, like the cards' captions.</summary>
    private static TextBlock Header(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        FontSize = 10.5,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(12, 8, 12, 3),
        Foreground = (Brush)System.Windows.Application.Current.Resources["BrushMuted"],
    };

    private static void PickFirst()
    {
        DropdownRow? first = VisibleRows().FirstOrDefault(r => r.Pick is not null && !r.KeepOpen);
        if (first is null) return;
        Close();
        first.Pick?.Invoke();
    }

    /// <summary>Closes the open dropdown, if any.</summary>
    public static void Close()
    {
        Action? closed = _onClosed;
        _onClosed = null;
        _live.Clear();
        if (_open is not null) _open.IsOpen = false;
        _open = null;
        _owner = null;
        _build = null;
        _search = null;
        _rows = null;
        closed?.Invoke();
    }

    private static Action? _onClosed;
    private static readonly List<(TextBlock Label, System.Windows.Shapes.Ellipse Dot, DropdownRow Row)> _live = new();

    /// <summary>Reads the detail text of every row again, in place: no row is rebuilt, so a click is never lost.</summary>
    public static void UpdateLive()
    {
        foreach ((TextBlock label, System.Windows.Shapes.Ellipse dot, DropdownRow row) in _live)
        {
            bool hot = row.Hot?.Invoke() == true;
            label.Text = row.Detail?.Invoke() ?? "";
            label.SetResourceReference(TextBlock.ForegroundProperty, hot ? "BrushAccentText" : "BrushMuted");
            dot.Visibility = hot ? Visibility.Visible : Visibility.Hidden;   // hidden, not collapsed: the space stays, so nothing moves
        }
    }

    private static void OnPress(object sender, MouseButtonEventArgs e)
    {
        // A press inside the open dropdown is for its own rows.
        if (_open?.Child is { } child && e.OriginalSource is DependencyObject origin && IsInside(origin, child)) return;

        _closedByLastPress = _open is { IsOpen: true };
        Close();
    }

    private static bool IsInside(DependencyObject start, DependencyObject container)
    {
        for (DependencyObject? d = start; d is not null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            if (ReferenceEquals(d, container)) return true;
        return false;
    }

    /// <summary>As high as the text beside it needs, so it keeps its distance from the edges of a button.</summary>
    private const double PictureSize = 16;

    /// <summary>A small picture in front of a text, in a row and on the button that opens the list.</summary>
    internal static System.Windows.Controls.Image PictureBox(System.Windows.Media.ImageSource? picture)
    {
        var image = new System.Windows.Controls.Image { Source = picture, Width = PictureSize, Height = PictureSize, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(image, System.Windows.Media.BitmapScalingMode.HighQuality);
        return image;
    }

    private static Button Entry(DropdownRow row)
    {
        var line = new DockPanel();
        var tick = new TextBlock { Text = row.Checked ? "\u2713" : "", Width = 18, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(tick, Dock.Left);
        line.Children.Add(tick);
        if (row.Picture is not null)
            line.Children.Add(PictureBox(row.Picture));
        if (row.Swatch is not null)
        {
            var dot = new Ellipse { Width = 12, Height = 12, Margin = new Thickness(0, 0, 8, 0), Fill = row.Swatch, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(dot, Dock.Left);
            line.Children.Add(dot);
        }
        if (row.Detail is not null)
        {
            // A dot at the far right marks the row where something is happening; the text sits left of it.
            var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Hidden };
            dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "BrushAccent");
            DockPanel.SetDock(dot, Dock.Right);
            line.Children.Add(dot);
            var detail = new TextBlock { MinWidth = 36, Margin = new Thickness(20, 0, 0, 0), TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(detail, Dock.Right);
            line.Children.Add(detail);
            _live.Add((detail, dot, row));
        }
        line.Children.Add(new TextBlock { Text = row.Text, VerticalAlignment = VerticalAlignment.Center });

        var button = new Button
        {
            Content = line,
            Style = (Style)System.Windows.Application.Current.Resources["RowButton"],   // a row, not a button: it never moves when pressed
            Padding = new Thickness(9, 0, 11, 0),
        };
        button.Click += (_, _) =>
        {
            if (!row.KeepOpen) Close();
            row.Pick?.Invoke();
        };
        return button;
    }

    private static Border Line() => new()
    {
        Height = 1,
        Margin = new Thickness(6, 4, 6, 4),
        Background = Brushes.Gray,
        Opacity = 0.35,
    };
}
