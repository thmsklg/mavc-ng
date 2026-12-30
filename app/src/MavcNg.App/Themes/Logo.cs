using System.Windows.Media;
using System.Windows.Media.Imaging;
using HouseStyle.Themes;

namespace MavcNg.App.Themes;

/// <summary>A logo the settings offer. The name is what the settings file keeps; the files are Resources/{Files}-*.ico.</summary>
public sealed record Logo(string Name, string DisplayName, string Files)
{
    public static readonly Logo Knob = new("knob", "Knob", "app");

    /// <summary>The MAVC letters of the first app, as they are on the enclosure.</summary>
    public static readonly Logo Legacy = new("legacy", "Legacy (MAVC letters)", "legacy");

    public static IReadOnlyList<Logo> All { get; } = new[] { Knob, Legacy };

    /// <summary>The size in the icon file that the settings show: twice the size on screen, so it is sharp on every display.</summary>
    private const int PictureSize = 48;

    /// <summary>The logo in the current theme and accent, for the list in the settings.</summary>
    public ImageSource Picture => BitmapFrame.Create(ThemePalettes.IconUri(this, ThemePalettes.Resolve(App.CurrentMode), App.CurrentAccent))
        .Decoder.Frames.First(f => f.PixelWidth == PictureSize);

    /// <summary>The logo with this name; the knob when there is none.</summary>
    public static Logo ByName(string? name) => All.FirstOrDefault(l => l.Name == name) ?? Knob;
}
