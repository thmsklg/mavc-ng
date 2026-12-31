using System.Windows;
using System.Windows.Media;
// Explicit name: an app that also uses WinForms has it twice
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace HouseStyle.Themes;

/// <summary>
/// How the parts look, apart from the colours: corners, size, buttons, fields, the window. The same parts, options and
/// ready-made styles as web/components.js (STYLE_PARTS, STYLES); keep them in sync. There is no table in the WPF kit, so
/// the "rows" part is missing here. The first option of a part is the Soft style. Works through the resources in Theme.xaml.
/// </summary>
public static class ThemeStyles
{
    public sealed record Option(string Name, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    /// <summary>Something a style decides, with the options to pick from.</summary>
    public sealed record Part(string Name, string DisplayName, IReadOnlyList<Option> Options);

    /// <summary>A ready-made combination. Parts holds only what differs from Soft.</summary>
    public sealed record Style(string Name, string DisplayName, string Hint, IReadOnlyDictionary<string, string> Parts)
    {
        public override string ToString() => DisplayName;
    }

    public static IReadOnlyList<Part> Parts { get; } = new Part[]
    {
        new("window", "Window", new Option[] { new("top", "Sidebar on top"), new("lines", "Lines"), new("panels", "Panels") }),
        new("corners", "Corners", new Option[] { new("soft", "Soft"), new("sharp", "Sharp"), new("round", "Round") }),
        new("size", "Spacing", new Option[] { new("normal", "Normal"), new("compact", "Compact"), new("roomy", "Roomy") }),
        new("buttons", "Buttons", new Option[] { new("edge", "Soft edge"), new("outline", "Outline"), new("flat", "No edge") }),
        new("main", "Main button", new Option[] { new("tint", "Tinted"), new("solid", "Solid") }),
        new("chosen", "Chosen items", new Option[] { new("grey", "Grey"), new("accent", "Accent") }),
        new("fields", "Text fields", new Option[] { new("edge", "Thin edge"), new("sunk", "Sunk in"), new("line", "Underline") }),
    };

    /// <summary>The first one is the default in every app.</summary>
    public static IReadOnlyList<Style> Styles { get; } = new Style[]
    {
        new("panels", "Panels", "Every area is its own rounded panel.",
            new Dictionary<string, string> { ["window"] = "panels", ["buttons"] = "flat" }),
        new("soft", "Soft", "Soft edges, no lines, the sidebar on top.", new Dictionary<string, string>()),
        new("classic", "Classic", "Thin lines between the areas, sharper corners.",
            new Dictionary<string, string> { ["window"] = "lines", ["corners"] = "sharp" }),
        new("flat", "Flat", "No edges at all, only fills.",
            new Dictionary<string, string> { ["buttons"] = "flat", ["fields"] = "sunk" }),
        new("compact", "Compact", "Smaller controls and less space, for windows full of things.",
            new Dictionary<string, string> { ["size"] = "compact", ["window"] = "lines", ["corners"] = "sharp" }),
        new("bold", "Bold", "More of the accent colour, outlined buttons and more space.",
            new Dictionary<string, string> { ["size"] = "roomy", ["buttons"] = "outline", ["main"] = "solid", ["chosen"] = "accent" }),
    };

    private static Dictionary<string, string> _current = Resolve(null);

    public static Style StyleByName(string? name) =>
        Styles.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) ?? Styles[0];

    /// <summary>
    /// Every part's option for a style and what the user changed in it. Anything unknown (an old or broken setting) falls
    /// back to the style's own option.
    /// </summary>
    public static Dictionary<string, string> Resolve(string? style, IReadOnlyDictionary<string, string>? changes = null)
    {
        IReadOnlyDictionary<string, string> own = StyleByName(style).Parts;
        return Parts.ToDictionary(p => p.Name, p =>
            changes is not null && changes.TryGetValue(p.Name, out string? picked) && p.Options.Any(o => o.Name == picked) ? picked
            : own.TryGetValue(p.Name, out string? option) ? option : p.Options[0].Name);
    }

    /// <summary>
    /// Sets the style. Call it at start before ThemePalettes.Apply, and whenever the choice changes. Save the style's name
    /// and only the changed parts.
    /// </summary>
    public static void Apply(string? style, IReadOnlyDictionary<string, string>? changes = null)
    {
        _current = Resolve(style, changes);
        var res = System.Windows.Application.Current.Resources;

        (double chip, double control, double popup, double card) = _current["corners"] switch
        {
            "sharp" => (2.0, 3.0, 4.0, 4.0),
            "round" => (7.0, 10.0, 14.0, 18.0),
            _ => (4.0, 6.0, 10.0, 12.0),
        };
        res["RadiusChip"] = new CornerRadius(chip);
        res["RadiusControl"] = new CornerRadius(control);
        res["RadiusPopup"] = new CornerRadius(popup);
        res["RadiusCard"] = new CornerRadius(card);
        res["RadiusRing"] = control + 3; // the focus ring runs outside the button
        res["RadiusRow"] = control;      // and inside a row of a list

        (res["ControlHeight"], res["CardPadding"]) = _current["size"] switch
        {
            "compact" => (28.0, new Thickness(10)),
            "roomy" => (38.0, new Thickness(20)),
            _ => (32.0, new Thickness(16)),
        };
        double pad = ((Thickness)res["CardPadding"]).Left;
        res["PartLineAcrossMargin"] = new Thickness(pad, 0, pad, 0);

        bool underline = _current["fields"] == "line";
        res["FieldBorder"] = underline ? new Thickness(0, 0, 0, 1) : new Thickness(1);
        res["RadiusField"] = new CornerRadius(underline ? 0 : control);

        string window = _current["window"];
        bool lines = window == "lines", panels = window == "panels";
        res["TopBorder"] = new Thickness(0, 0, 0, lines ? 1 : 0);
        res["StatusBorder"] = new Thickness(0, lines ? 1 : 0, 0, 0);
        res["SideBorder"] = new Thickness(0, 0, lines ? 1 : 0, 0);
        res["SideBorderRight"] = new Thickness(lines ? 1 : 0, 0, 0, 0);
        res["RadiusArea"] = new CornerRadius(panels ? card : 0);
        res["RadiusSide"] = panels ? new CornerRadius(card) : lines ? new CornerRadius(0) : new CornerRadius(0, card, card, 0);
        res["RadiusSideRight"] = panels ? new CornerRadius(card) : lines ? new CornerRadius(0) : new CornerRadius(card, 0, 0, card);
        // 4 px round each area and the window: 8 px between them, however the app nests its areas
        res["WindowInset"] = res["AreaMargin"] = new Thickness(panels ? 4 : 0);

        ThemePalettes.Repaint();
    }

    /// <summary>The brushes a style decides. ThemePalettes.Apply calls this after its own, so a new theme keeps the style.</summary>
    internal static void Paint(ResourceDictionary res, ThemePalettes.Base b, string accent, string accentText)
    {
        KeyboardRing.Watch();   // here and not in a static constructor: style names can be read on any thread
        SolidColorBrush Over(string top, string under, double amount) => ThemePalettes.Brush(ThemePalettes.Mix(top, under, amount));

        switch (_current["buttons"])
        {
            case "outline":
                res["BrushMain"] = res["BrushDangerTint"] = Brushes.Transparent;
                res["BrushMainHover"] = Over(accent, b.Surface, 0.12);
                res["BrushMainEdge"] = Over(accent, b.Surface, 0.55);
                res["BrushDangerTintHover"] = Over(b.Danger, b.Surface, 0.12);
                res["BrushDangerLine"] = Over(b.Danger, b.Surface, 0.55);
                break;
            case "flat":
                res["BrushMainEdge"] = res["BrushDangerLine"] = Brushes.Transparent;
                res["BrushMain"] = Over(accent, b.Surface, 0.27);
                res["BrushMainHover"] = Over(accent, b.Surface, 0.33);
                res["BrushDangerTint"] = Over(b.Danger, b.Surface, 0.24);
                res["BrushDangerTintHover"] = Over(b.Danger, b.Surface, 0.30);
                break;
            default:
                res["BrushMain"] = res["BrushTint"];
                res["BrushMainHover"] = res["BrushTintHover"];
                res["BrushMainEdge"] = res["BrushAccentLine"];
                break;
        }

        res["BrushMainText"] = res["BrushAccentText"];
        if (_current["main"] == "solid")
        {
            // the full accent as a fill, with text that stays readable on it in light and dark
            string fill = b.DarkMode ? accent : accentText;
            res["BrushMain"] = ThemePalettes.Brush(fill);
            res["BrushMainHover"] = Over(fill, b.Text, 0.88);
            res["BrushMainEdge"] = Brushes.Transparent;
            res["BrushMainText"] = ThemePalettes.Brush(b.DarkMode ? "#111111" : "#FFFFFF");
        }

        if (_current["chosen"] == "accent")
        {
            res["BrushActive"] = Over(accent, b.Surface, 0.26);
            res["BrushActiveHover"] = Over(accent, b.Surface, 0.32);
        }

        PaintButtons(res, b, b.Raised);
        (res["BrushField"], res["BrushFieldEdge"]) = _current["fields"] switch
        {
            "sunk" => (res["BrushBackground"], Brushes.Transparent),
            "line" => (Brushes.Transparent, res["BrushMuted"]),
            _ => (res["BrushControl"], res["BrushEdge"]),
        };
        // the underline is already in the ring's grey
        res["BrushFieldFocus"] = _current["fields"] == "line" ? res["BrushText"] : res["BrushRing"];

        string window = _current["window"];
        res["BrushArea"] = window == "panels" ? res["BrushSurface"] : Brushes.Transparent;
        // the colour a page lies on, whether its area paints it or the window behind does (for ScrollFade)
        res["BrushPage"] = window == "panels" ? res["BrushSurface"] : res["BrushBackground"];
        res["BrushPartLine"] = window == "panels" ? res["BrushLine"] : Brushes.Transparent;
        res["BrushStatus"] = window == "top" ? Brushes.Transparent : res["BrushSurface"];

        _base = b;
        for (int i = Areas.Count - 1; i >= 0; i--)
        {
            if (Areas[i].TryGetTarget(out FrameworkElement? area)) PaintArea(area);
            else Areas.RemoveAt(i);
        }
    }

    /// <summary>Buttons and edges are a small step from what is behind them: the page, a panel or a card.</summary>
    private static void PaintButtons(ResourceDictionary res, ThemePalettes.Base b, string under)
    {
        SolidColorBrush Over(double amount) => ThemePalettes.Brush(ThemePalettes.Mix(b.Text, under, amount));

        res["BrushEdge"] = Over(0.13);
        (res["BrushButton"], res["BrushButtonHover"], res["BrushButtonEdge"]) = _current["buttons"] switch
        {
            "outline" => (Brushes.Transparent, Over(0.08), Over(0.28)),
            "flat" => (Over(0.09), Over(0.14), Brushes.Transparent),
            _ => (Over(0.09), Over(0.14), res["BrushEdge"]),
        };
        if (_current["fields"] == "edge") res["BrushFieldEdge"] = res["BrushEdge"];
        else res.Remove("BrushFieldEdge");   // an area then uses the app's, which Paint sets
        // a sunken field has the page's colour, but on the page itself a step away from it, or it can't be seen
        if (_current["fields"] == "sunk") res["BrushField"] = ThemePalettes.Brush(under == b.Background ? b.Control : b.Background);
        else res.Remove("BrushField");
    }

    private static readonly List<WeakReference<FrameworkElement>> Areas = new();
    private static ThemePalettes.Base? _base;

    /// <summary>
    /// What an element is, so that the buttons on it get their grey from its colour: "content", "status", "side" or "card".
    /// The Border styles in Theme.xaml set it. It gives the element its own BrushButton, BrushButtonHover, BrushButtonEdge,
    /// BrushEdge and BrushField, so everything inside that uses those as DynamicResource follows.
    /// </summary>
    public static readonly DependencyProperty AreaProperty = DependencyProperty.RegisterAttached(
        "Area", typeof(string), typeof(ThemeStyles), new PropertyMetadata(null, OnAreaChanged));

    public static string? GetArea(DependencyObject element) => (string?)element.GetValue(AreaProperty);

    public static void SetArea(DependencyObject element, string? value) => element.SetValue(AreaProperty, value);

    private static void OnAreaChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement area) return;
        if (e.OldValue is null) Areas.Add(new WeakReference<FrameworkElement>(area));
        PaintArea(area);
    }

    private static void PaintArea(FrameworkElement area)
    {
        if (_base is not { } b || GetArea(area) is not { } kind) return;
        string window = _current["window"];
        PaintButtons(area.Resources, b, kind switch
        {
            "content" => window == "panels" ? b.Surface : b.Background,
            "status" => window == "top" ? b.Background : b.Surface,
            "side" => b.Surface,
            _ => b.Raised,
        });
    }

    /// <summary>
    /// The text colour of a TextBox; the TextBox style in Theme.xaml binds it. WPF keeps drawing the old colour when the
    /// field was hidden while its size and then its colour changed (another spacing, then another theme), so a colour
    /// that changes on a hidden field draws its text again once the field is shown.
    /// </summary>
    public static readonly DependencyProperty TextColourProperty = DependencyProperty.RegisterAttached(
        "TextColour", typeof(Brush), typeof(ThemeStyles), new PropertyMetadata(null, OnTextColourChanged));

    public static Brush? GetTextColour(DependencyObject element) => (Brush?)element.GetValue(TextColourProperty);

    public static void SetTextColour(DependencyObject element, Brush? value) => element.SetValue(TextColourProperty, value);

    private static void OnTextColourChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is null || d is not UIElement { IsVisible: false } field) return;
        field.IsVisibleChanged -= RedrawOnceShown;
        field.IsVisibleChanged += RedrawOnceShown;
    }

    private static void RedrawOnceShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not UIElement { IsVisible: true } field) return;
        field.IsVisibleChanged -= RedrawOnceShown;
        Redraw(field);
    }

    private static void Redraw(DependencyObject element)
    {
        if (element is UIElement ui)
        {
            ui.InvalidateMeasure();
            ui.InvalidateArrange();
            ui.InvalidateVisual();
        }
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) Redraw(VisualTreeHelper.GetChild(element, i));
    }
}
