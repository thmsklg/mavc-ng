using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace AppKit.Themes;

/// <summary>
/// Colours for the window: a base (dark or light) plus an accent preset. The same values as web/tokens.css and
/// web/components.js (ACCENTS); keep them in sync. Brushes are replaced at runtime, so use DynamicResource.
/// Partial, so an app adds its own members in a file of its own and keeps this one identical to app-kit.
/// </summary>
public static partial class ThemePalettes
{
    /// <summary>What the user picks: follow Windows, or force a base.</summary>
    public sealed record Mode(string Name, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    public static readonly Mode FollowSystem = new("system", "System");
    public static readonly Mode DarkMode = new("dark", "Dark");
    public static readonly Mode LightMode = new("light", "Light");
    public static readonly Mode OledMode = new("oled", "OLED black");

    public static IReadOnlyList<Mode> Modes { get; } = new[] { FollowSystem, DarkMode, LightMode, OledMode };

    /// <summary>An accent preset: colour and tint-text colour for each base.</summary>
    public sealed partial record Accent(string Name, string DisplayName, string Dark, string Light, string DarkText, string LightText);

    public static readonly Accent Green = new("green", "Green", "#7EBC0A", "#5B8700", "#A6D85A", "#456800");
    public static readonly Accent Blue = new("blue", "Blue", "#4AA3E8", "#1F6FB8", "#7CC0F2", "#185C99");
    public static readonly Accent Violet = new("violet", "Violet", "#A78BFA", "#6D4FD8", "#C4B1FC", "#5A3CC0");
    public static readonly Accent Amber = new("amber", "Amber", "#F2B33D", "#A35F0B", "#F7C96E", "#87500A");
    public static readonly Accent Rose = new("rose", "Rose", "#F47A8E", "#C8284A", "#F8A1B0", "#A81F3D");
    public static readonly Accent Teal = new("teal", "Teal", "#3DBBAE", "#1D7F75", "#6FD3C8", "#176A62");

    /// <summary>
    /// The Windows accent colour (Settings, Personalisation, Colours), read when asked, so a change in Windows follows.
    /// Choosing it makes every accent in the app that colour, instead of a preset: never a mix of the two.
    /// </summary>
    public static Accent Windows
    {
        get
        {
            System.Windows.Media.Color c = SystemParameters.WindowGlassColor;
            if (_windows is not null && _windowsColor == c) return _windows;
            string hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            _windowsColor = c;
            return _windows = new Accent("windows", "Windows", hex, Mix(hex, "#000000", 0.85), Mix(hex, "#FFFFFF", 0.65), Mix(hex, "#000000", 0.75));
        }
    }

    private static Accent? _windows;
    private static System.Windows.Media.Color _windowsColor;

    /// <summary>The name of the accent built from a colour the user chose.</summary>
    public const string CustomName = "custom";

    /// <summary>
    /// An accent from a colour the user picked (#RRGGBB). A colour too dark for the dark base, or too light for the light
    /// base, is lightened or darkened until it reads. Anything that is not a colour gives the green preset's colour.
    /// </summary>
    public static Accent Custom(string? hex)
    {
        hex = NormalHex(hex) ?? Green.Dark;
        if (_custom is not null && _customHex == hex) return _custom;
        _customHex = hex;
        return _custom = new Accent(CustomName, "Custom", Readable(hex, dark: true), Readable(hex, dark: false),
            Mix(Readable(hex, dark: true), "#FFFFFF", 0.35), Mix(Readable(hex, dark: false), "#000000", 0.25));
    }

    private static Accent? _custom;
    private static string _customHex = "";

    /// <summary>"#RRGGBB" in upper case, or null when the text is not a colour. "RGB" shorthand and a missing "#" are accepted.</summary>
    public static string? NormalHex(string? text)
    {
        string t = (text ?? "").Trim().TrimStart('#');
        if (t.Length == 3) t = string.Concat(t.Select(ch => $"{ch}{ch}"));
        return t.Length == 6 && t.All(Uri.IsHexDigit) ? "#" + t.ToUpperInvariant() : null;
    }

    private static double Luminance(string hex)
    {
        double C(int i) { double v = Convert.ToInt32(hex.Substring(1 + 2 * i, 2), 16) / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * C(0) + 0.7152 * C(1) + 0.0722 * C(2);
    }

    private static string Readable(string hex, bool dark)
    {
        for (int i = 0; i < 10; i++)
        {
            double l = Luminance(hex);
            if (dark ? l >= 0.18 : l <= 0.30) break;
            hex = Mix(dark ? "#FFFFFF" : "#000000", hex, 0.10);
        }
        return hex;
    }

    /// <summary>
    /// Sets the font of all text, or the default (Segoe UI Variable) for an empty name. A name that is not installed
    /// falls back to Segoe UI. Icon fonts are named explicitly where they are used, so they are not affected.
    /// </summary>
    public static void ApplyFont(string? family)
    {
        var res = System.Windows.Application.Current.Resources;
        if (string.IsNullOrWhiteSpace(family))
        {
            res["FontText"] = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI");
            res["FontDisplay"] = new System.Windows.Media.FontFamily("Segoe UI Variable Display, Segoe UI");
        }
        else
        {
            res["FontText"] = res["FontDisplay"] = new System.Windows.Media.FontFamily($"{family}, Segoe UI");
        }
    }

    /// <summary>The installed fonts that can show ordinary text, by name. Symbol and icon fonts are left out.</summary>
    public static IReadOnlyList<string> TextFonts()
    {
        var names = new List<string>();
        foreach (System.Windows.Media.FontFamily family in Fonts.SystemFontFamilies)
        {
            try
            {
                if (family.FamilyTypefaces.Count == 0) continue;
                if (!family.GetTypefaces().First().TryGetGlyphTypeface(out GlyphTypeface? glyphs)) continue;
                if (glyphs.CharacterToGlyphMap.ContainsKey('A') && glyphs.CharacterToGlyphMap.ContainsKey('0')
                    && glyphs.CharacterToGlyphMap.ContainsKey('a') && !glyphs.Symbol)
                    names.Add(family.Source);
            }
            catch (Exception) { /* a broken font file is left out */ }
        }
        names.Sort(StringComparer.CurrentCultureIgnoreCase);
        return names;
    }

    public static IReadOnlyList<Accent> Accents => new[] { Windows, Green, Blue, Violet, Amber, Rose, Teal };

    /// <summary>The colours of one base.</summary>
    public sealed record Base(
        string Name, string Background, string Surface, string Raised, string Control, string ControlHover,
        string Line, string Text, string Muted, string Danger, bool DarkMode);

    public static readonly Base DarkBase = new("dark",
        Background: "#1A1A1A", Surface: "#212121", Raised: "#282828", Control: "#2C2C2C", ControlHover: "#363636",
        Line: "#383838", Text: "#EAEAEA", Muted: "#969696", Danger: "#F2706E", DarkMode: true);

    public static readonly Base LightBase = new("light",
        Background: "#F2F2F2", Surface: "#FAFAFA", Raised: "#FFFFFF", Control: "#E4E4E4", ControlHover: "#D8D8D8",
        Line: "#D4D4D4", Text: "#1F1F1F", Muted: "#666666", Danger: "#C62F2F", DarkMode: false);

    /// <summary>Black, only when picked by hand. Dark itself stays grey, which is easier on the eyes.</summary>
    public static readonly Base OledBase = new("oled",
        Background: "#000000", Surface: "#0B0B0B", Raised: "#141414", Control: "#1A1A1A", ControlHover: "#242424",
        Line: "#242424", Text: "#F2F2F2", Muted: "#8C8C8C", Danger: "#F2706E", DarkMode: true);

    /// <summary>Resolves a mode to a base. "System" follows the Windows app theme.</summary>
    public static Base Resolve(Mode mode) => mode.Name switch
    {
        "dark" => DarkBase,
        "light" => LightBase,
        "oled" => OledBase,
        _ => SystemUsesLightTheme() ? LightBase : DarkBase,
    };

    public static bool SystemUsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 1;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static Mode ModeByName(string? name) =>
        Modes.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)) ?? FollowSystem;

    public static Accent AccentByName(string? name) =>
        Accents.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) ?? Green;

    /// <summary>Replaces the application's brushes for the given base and accent.</summary>
    public static void Apply(Base b, Accent accent)
    {
        _painted = (b, accent);
        var res = System.Windows.Application.Current.Resources;
        string accentHex = b.DarkMode ? accent.Dark : accent.Light;
        res["BrushBackground"] = Brush(b.Background);
        res["BrushSurface"] = Brush(b.Surface);
        res["BrushRaised"] = Brush(b.Raised);
        res["BrushControl"] = Brush(b.Control);
        res["BrushControlHover"] = Brush(b.ControlHover);
        res["BrushLine"] = Brush(b.Line);
        res["BrushActive"] = Brush(Mix(b.Text, b.Surface, 0.20));        // what is on or chosen: a lighter grey, never the accent
        res["BrushActiveHover"] = Brush(Mix(b.Text, b.Surface, 0.25));
        res["BrushIcon"] = Brush(Mix(b.Text, b.Surface, 0.78));          // an icon button that is not on
        res["BrushText"] = Brush(b.Text);
        res["BrushMuted"] = Brush(b.Muted);
        res["BrushRing"] = res["BrushMuted"];   // where the keyboard is
        res["BrushAccent"] = Brush(accentHex);
        res["BrushAccentText"] = Brush(b.DarkMode ? accent.DarkText : accent.LightText);
        res["BrushTint"] = Brush(Mix(accentHex, b.Surface, 0.20));
        res["BrushTintHover"] = Brush(Mix(accentHex, b.Surface, 0.26));
        res["BrushAccentLine"] = Brush(Mix(accentHex, b.Surface, 0.27));
        res["BrushAccentDim"] = Brush(Dim(accentHex));   // large accent areas: timeline fill, progress
        res["BrushAccentLoud"] = Brush(Loud(accentHex));
        res["BrushDanger"] = Brush(b.Danger);
        res["BrushDangerTint"] = Brush(Mix(b.Danger, b.Surface, 0.19));
        res["BrushDangerTintHover"] = Brush(Mix(b.Danger, b.Surface, 0.25));
        res["BrushDangerLine"] = Brush(Mix(b.Danger, b.Surface, 0.26));
        ThemeStyles.Paint(res, b, accentHex, b.DarkMode ? accent.DarkText : accent.LightText);
        // Fluent ThemeMode (.NET 9+) is marked experimental; it themes scrollbars and built-in parts to match.
#pragma warning disable WPF0001
        System.Windows.Application.Current.ThemeMode = b.DarkMode ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001
    }

    private static (Base Base, Accent Accent)? _painted;

    /// <summary>The same colours again, after the style changed. Does nothing before the first Apply.</summary>
    internal static void Repaint()
    {
        if (_painted is var (b, accent)) Apply(b, accent);
    }

    /// <summary>The darker accent of large areas. An app uses it for a colour of its own that is drawn like the accent.</summary>
    public static string Dim(string hex) => Mix(hex, "#000000", 0.70);

    /// <summary>The lighter accent of a live level, drawn on <see cref="Dim"/>: about three times as bright, so the two can be told apart at a glance.</summary>
    public static string Loud(string hex) => Mix(hex, "#FFFFFF", 0.50);

    /// <summary>Mixes <paramref name="top"/> over <paramref name="under"/> by the given amount (like CSS color-mix).</summary>
    internal static string Mix(string top, string under, double amount)
    {
        int C(string hex, int i) => Convert.ToInt32(hex.Substring(1 + 2 * i, 2), 16);
        int M(int i) => (int)Math.Round(C(top, i) * amount + C(under, i) * (1 - amount));
        return $"#{M(0):X2}{M(1):X2}{M(2):X2}";
    }

    internal static SolidColorBrush Brush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}
