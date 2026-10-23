using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Cursors = System.Windows.Input.Cursors;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using ScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility;

namespace MavcNg.App;

/// <summary>One line of a dropdown. A row with no Pick is a separator line.</summary>
public sealed record DropdownRow(string Text, bool Checked, Brush? Swatch, Action? Pick, bool KeepOpen = false)
{
    public static DropdownRow Separator { get; } = new(string.Empty, false, null, null);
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

    /// <summary>
    /// Opens the dropdown under owner. build is called now and again whenever Rebuild runs.
    /// With searchable, a search box at the top filters the rows as you type; Enter picks the first match.
    /// </summary>
    public static void Show(FrameworkElement owner, Func<IEnumerable<DropdownRow>> build, bool searchable = false)
    {
        Close();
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
            _search = new TextBox { Margin = new Thickness(2, 2, 2, 6), Tag = "Search", ToolTip = "Type to filter. Enter picks the first match." };
            _search.TextChanged += (_, _) => FillRows();
            _search.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { Close(); e.Handled = true; }
                else if (e.Key == Key.Enter) { PickFirst(); e.Handled = true; }
            };
            root.Children.Add(_search);
        }
        _rows = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = _rows, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        _open.Child = new Border
        {
            Background = (Brush)owner.FindResource("BrushSurface"),
            BorderBrush = (Brush)owner.FindResource("BrushTrack"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4),
            Margin = new Thickness(0, 4, 0, 0),
            Child = root,
        };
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

    /// <summary>The rows that match the search text. Separators and rows that keep the menu open always stay.</summary>
    private static IEnumerable<DropdownRow> VisibleRows()
    {
        if (_build is null) return Array.Empty<DropdownRow>();
        string filter = _search?.Text.Trim() ?? "";
        if (filter.Length == 0) return _build();
        return _build().Where(r => r.Pick is null || r.KeepOpen || r.Text.Contains(filter, StringComparison.OrdinalIgnoreCase));
    }

    private static void FillRows()
    {
        if (_rows is null) return;
        _rows.Children.Clear();
        foreach (DropdownRow row in VisibleRows())
            _rows.Children.Add(row.Pick is null ? Line() : Entry(row));
    }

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
        if (_open is not null) _open.IsOpen = false;
        _open = null;
        _owner = null;
        _build = null;
        _search = null;
        _rows = null;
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

    private static Button Entry(DropdownRow row)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(new TextBlock { Text = row.Checked ? "\u2713" : "", Width = 18, VerticalAlignment = VerticalAlignment.Center });
        if (row.Swatch is not null)
            line.Children.Add(new Ellipse { Width = 12, Height = 12, Margin = new Thickness(0, 0, 8, 0), Fill = row.Swatch, VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock { Text = row.Text, VerticalAlignment = VerticalAlignment.Center });

        var button = new Button
        {
            Content = line,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
            Padding = new Thickness(10, 5, 12, 5),
            Margin = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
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
