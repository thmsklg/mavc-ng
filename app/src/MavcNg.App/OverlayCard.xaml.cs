using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AppKit.Themes;

// WinForms is imported implicitly; these names exist in both libraries.
using Brushes = System.Windows.Media.Brushes;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using UserControl = System.Windows.Controls.UserControl;

namespace MavcNg.App;

/// <summary>How the overlay looks: the settings every card shares.</summary>
public sealed record OverlayLook(string Style, bool Needle = false, bool Number = true, bool Indicator = true, bool Name = true,
    bool Background = true, double Scale = 0.6, double Opacity = 0.6, bool Index = true, string TextColor = "#FFFFFF",
    string BackColor = "#202020", string BarColor = "", string Halo = "text", int HaloSize = 6, string HaloColor = "#000000");

/// <summary>
/// One knob on the overlay: a dial, a slim ring, a bar, or a large number with a bar, as chosen in the settings.
/// The dial covers the whole 270 degree travel of a potentiometer: 0% at the lower left, 100% at the lower right.
/// </summary>
public partial class OverlayCard : UserControl
{
    private const double DialSize = 112;
    private const double Center = DialSize / 2;
    private const double Radius = 46;

    // A potentiometer travels 270 degrees: from the lower left, over the top, to the lower right.
    private const double StartAngle = 225;
    private const double Sweep = 270;

    public OverlayCard()
    {
        InitializeComponent();
        TrackPath.Data = Arc(100);
    }

    /// <summary>
    /// Draws one knob. <paramref name="active"/> is the knob being turned; when all knobs are shown, the others
    /// are dimmed so the eye goes to the one that moves.
    /// </summary>
    public void Show(int knobNumber, string? title, int level, OverlayLook look, bool active = true)
    {
        string style = look.Style == "percent" ? "both" : look.Style;   // the old number-only style now always has its bar
        ApplyStyle(style, look.Number, look.Name, look.Index);
        ApplyColours(look);
        ApplyParts(look);
        Opacity = active ? 1.0 : 0.5;

        TitleText.Text = title ?? $"Knob {knobNumber}";   // "#2 Discord" when the knob has a name
        DialName.Text = $"{knobNumber}";                   // the arc's gap is narrow: the number alone reads well there
        BarPercentText.Text = $"{level}%";
        LevelText.Text = $"{level}%";
        LevelFill.Width = BarWidth(level);
        DialText.Text = $"{level}";
        ValuePath.Data = Arc(level);
        if (KnobNumber != knobNumber) _sound = 0;   // the card showed another knob until now
        KnobNumber = knobNumber;
        _level = level;
        ColourSound();
        DrawSound();
        PointerPath.Data = Pointer(level);
        PlaceIndicator(level);
        CentreNumber();
    }

    /// <summary>Which knob this card shows, counted from 1.</summary>
    public int KnobNumber { get; private set; }

    private int _level;
    private double _sound;

    /// <summary>The live level: how loud the knob is right now, 0 to 1 of its level. 0 draws nothing.</summary>
    public void ShowSound(double loudness)
    {
        if (loudness == _sound) return;
        _sound = loudness;
        DrawSound();
    }

    /// <summary>The live level is a thin line inside the level, this much of its width, so the level itself always stays in sight.</summary>
    private const double SoundShare = 0.4;

    /// <summary>How much of the level's colour the line keeps; the rest is black, or white on a level that is dark itself.</summary>
    private const double SoundTint = 0.2;

    /// <summary>Below this brightness (0 to 255) black could not be told from the level.</summary>
    private const double DarkTo = 70;

    private Color? _soundOn;

    private void ColourSound()
    {
        Color level = (LevelFill.Background as SolidColorBrush)?.Color ?? Colors.Black;
        if (_soundOn == level) return;
        _soundOn = level;
        bool dark = 0.299 * level.R + 0.587 * level.G + 0.114 * level.B < DarkTo;
        Brush sound = ThemePalettes.Brush(ThemePalettes.Mix($"#{level.R:X2}{level.G:X2}{level.B:X2}", dark ? "#FFFFFF" : "#000000", SoundTint));
        SoundPath.Stroke = sound;
        SoundFill.Background = sound;
    }

    private void DrawSound()
    {
        double loud = _level * Math.Clamp(_sound, 0, 1);
        SoundPath.Data = Arc(loud);
        // Inside the bar, with the same space at its ends as above and below it.
        double height = LevelBar.Height * SoundShare;
        double space = (LevelBar.Height - height) / 2;
        SoundFill.Height = height;
        SoundFill.CornerRadius = new CornerRadius(height / 2);
        SoundFill.Margin = new Thickness(space, 0, 0, 0);
        SoundFill.Width = Math.Max(0, BarWidth(loud) - 2 * space);
    }

    private double BarWidth(double level) => LevelBar.Width * Math.Clamp(level, 0, 100) / 100.0;

    /// <summary>
    /// Every style shows three things: the level as a picture (arc or bar), the percentage, and which knob it is.
    /// The percentage and the knob name can each be switched off.
    /// </summary>
    private void ApplyStyle(string style, bool number, bool name, bool index)
    {
        bool dial = style is "dial" or "ring";
        bool bar = style == "bar";
        DialPanel.Visibility = Visible(dial);
        DialText.Visibility = Visible(dial && number);
        DialName.Visibility = Visible(dial && index);

        TitleRow.Visibility = Visible(!dial && (name || (bar && number)));
        TitleText.Visibility = Visible(name);
        BarPercentText.Visibility = Visible(bar && number);
        LevelText.Visibility = Visible(style == "both" && number);
        LevelBar.Visibility = Visible(!dial);

        // The ring is the slimmer arc.
        double width = style == "ring" ? 5 : 9;
        TrackPath.StrokeThickness = width;
        ValuePath.StrokeThickness = width;
        SoundPath.StrokeThickness = width * SoundShare;
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Needle, indicator, background, size and opacity, as chosen in the settings.</summary>
    private void ApplyParts(OverlayLook look)
    {
        Color back = ParseColour(look.BackColor, Color.FromRgb(0x20, 0x20, 0x20));
        PointerPath.Visibility = Visible(DialPanel.Visibility == Visibility.Visible && look.Needle);
        IndicatorDot.Visibility = Visible(look.Indicator);

        Card.Background = look.Background
            ? new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(look.Opacity, 0.0, 1.0) * 255), back.R, back.G, back.B))
            : Brushes.Transparent;
        Card.BorderThickness = look.Background && look.Opacity >= 0.05 ? new Thickness(1) : new Thickness(0);

        Card.LayoutTransform = new ScaleTransform(look.Scale, look.Scale);
    }

    private (string, string, string, string, int, string)? _colourKey;

    /// <summary>
    /// The text colour, the level colour and the halo. Done only when one of them changed: a turning knob redraws the
    /// card many times a second, and brushes and effects are built once and frozen.
    /// </summary>
    private void ApplyColours(OverlayLook look)
    {
        var key = (look.TextColor, look.BackColor, look.BarColor, look.Halo, look.HaloSize, look.HaloColor);
        if (_colourKey == key) return;
        _colourKey = key;

        Color text = ParseColour(look.TextColor, Colors.White);
        Brush strong = Frozen(new SolidColorBrush(text));
        Brush soft = Frozen(new SolidColorBrush(Color.FromArgb(0xDD, text.R, text.G, text.B)));
        Brush track = Frozen(new SolidColorBrush(Color.FromArgb(0x55, text.R, text.G, text.B)));
        TrackPath.Stroke = track;
        LevelTrack.Background = track;
        PointerPath.Stroke = strong;
        IndicatorDot.Fill = strong;
        DialText.Foreground = strong;
        BarPercentText.Foreground = strong;
        LevelText.Foreground = strong;
        DialName.Foreground = soft;
        TitleText.Foreground = soft;
        Card.BorderBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x33, text.R, text.G, text.B)));

        // The level follows the accent until a colour is chosen.
        if (string.IsNullOrWhiteSpace(look.BarColor))
        {
            ValuePath.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "BrushAccent");
            LevelFill.SetResourceReference(Border.BackgroundProperty, "BrushAccent");
        }
        else
        {
            Brush bar = Frozen(new SolidColorBrush(ParseColour(look.BarColor, text)));
            ValuePath.Stroke = bar;
            LevelFill.Background = bar;
        }

        // The halo: around the text only, or around the shapes too.
        System.Windows.Media.Effects.Effect? halo = null;
        if (look.Halo != "off" && look.HaloSize > 0)
        {
            var glow = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = look.HaloSize,
                ShadowDepth = 0,
                Opacity = 1.0,
                Color = ParseColour(look.HaloColor, Colors.Black),
            };
            glow.Freeze();
            halo = glow;
        }
        System.Windows.Media.Effects.Effect? shapes = look.Halo == "all" ? halo : null;
        foreach (UIElement text1 in new UIElement[] { DialText, DialName, TitleText, BarPercentText, LevelText })
            text1.Effect = halo;
        foreach (UIElement shape in new UIElement[] { TrackPath, ValuePath, PointerPath, IndicatorDot, LevelBar })
            shape.Effect = shapes;
    }

    private static Brush Frozen(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    /// <summary>A colour from #RRGGBB text; the fallback when it is empty or not a colour.</summary>
    internal static Color ParseColour(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            return System.Windows.Media.ColorConverter.ConvertFromString(hex) is Color c ? c : fallback;
        }
        catch (FormatException)
        {
            return fallback;
        }
    }

    /// <summary>Puts the number exactly in the middle of the dial, using its measured size.</summary>
    private void CentreNumber()
    {
        DialText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size size = DialText.DesiredSize;
        Canvas.SetLeft(DialText, Center - size.Width / 2);
        Canvas.SetTop(DialText, Center - size.Height / 2 - 2);  // optically centred: digits sit low in their line box

        // The knob name: centred in the gap between the arc's two ends, level with them.
        DialName.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Size nameSize = DialName.DesiredSize;
        double endsY = PointOnCircle(StartAngle).Y;
        Canvas.SetLeft(DialName, Center - nameSize.Width / 2);
        Canvas.SetTop(DialName, endsY - nameSize.Height / 2);
    }

    /// <summary>Moves the white dot onto the arc at the current level.</summary>
    private void PlaceIndicator(int level)
    {
        Point p = PointOnCircle(StartAngle - Sweep * Math.Clamp(level, 0, 100) / 100.0);
        Canvas.SetLeft(IndicatorDot, p.X - IndicatorDot.Width / 2);
        Canvas.SetTop(IndicatorDot, p.Y - IndicatorDot.Height / 2);
    }

    /// <summary>The arc from the start of travel to the given level, in the dial's coordinates.</summary>
    private static Geometry Arc(double level)
    {
        double clamped = Math.Clamp(level, 0, 100);
        if (clamped <= 0.5)
            return Geometry.Empty;

        Point start = PointOnCircle(StartAngle);
        double sweep = Sweep * clamped / 100.0;
        Point end = PointOnCircle(StartAngle - sweep);

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new Size(Radius, Radius),
            IsLargeArc = sweep > 180,
            SweepDirection = SweepDirection.Clockwise,
        });
        return new PathGeometry(new[] { figure });
    }

    /// <summary>A short line from near the centre toward the current level.</summary>
    private static Geometry Pointer(double level)
    {
        double angle = StartAngle - Sweep * Math.Clamp(level, 0, 100) / 100.0;
        Point from = PointOnCircle(angle, Radius * 0.62);   // starts outside the number, so the two never overlap
        Point to = PointOnCircle(angle, Radius - 6);
        var figure = new PathFigure { StartPoint = from, IsClosed = false };
        figure.Segments.Add(new LineSegment(to, true));
        return new PathGeometry(new[] { figure });
    }

    private static Point PointOnCircle(double degrees, double radius = Radius) =>
        new(Center + radius * Math.Cos(Radians(degrees)), Center - radius * Math.Sin(Radians(degrees)));

    private static double Radians(double degrees) => degrees * Math.PI / 180.0;
}
