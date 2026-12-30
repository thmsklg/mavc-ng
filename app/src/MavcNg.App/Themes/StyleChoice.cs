using HouseStyle.Themes;

namespace MavcNg.App.Themes;

/// <summary>A style and what the user changed in it. Changes holds only the parts that differ from the style's own.</summary>
public sealed record StyleChoice(ThemeStyles.Style Style, IReadOnlyDictionary<string, string> Changes)
{
    /// <summary>Reads a saved choice. No style or an unknown one becomes the default; unknown parts and options are dropped.</summary>
    public static StyleChoice Read(string? style, IReadOnlyDictionary<string, string>? changes)
    {
        ThemeStyles.Style known = ThemeStyles.StyleByName(style);
        Dictionary<string, string> own = ThemeStyles.Resolve(known.Name);
        return new(known, ThemeStyles.Resolve(known.Name, changes).Where(p => p.Value != own[p.Key]).ToDictionary());
    }

    /// <summary>What the config keeps: nothing for the default style, so an app nobody changed follows a new default.</summary>
    public string SavedName => Style == ThemeStyles.Styles[0] ? "" : Style.Name;

    /// <summary>The name of the option a part has now, whether from the style or changed.</summary>
    public string OptionOf(string part) => ThemeStyles.Resolve(Style.Name, Changes)[part];

    /// <summary>The same style with one part set to an option. The style's own option is no change.</summary>
    public StyleChoice With(string part, string option)
    {
        Dictionary<string, string> parts = ThemeStyles.Resolve(Style.Name, Changes);
        parts[part] = option;
        return Read(Style.Name, parts);
    }
}
