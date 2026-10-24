namespace MavcNg.Core.Config;

/// <summary>
/// A volume preset: sets the chosen targets to one percentage, on demand. Triggered by a global hotkey,
/// for example to turn a game down during a boss fight so teammates can be heard.
/// </summary>
public sealed class PresetConfig
{
    public string Name { get; set; } = "New preset";

    /// <summary>Volume to set each target to, 0 to 100.</summary>
    public int Percent { get; set; } = 10;

    /// <summary>Global hotkey such as "Ctrl+Alt+B". Empty when none is set.</summary>
    public string Hotkey { get; set; } = "";

    public List<TargetEntry> Targets { get; set; } = new();

    /// <summary>Whole knobs this preset sets (0-based): everything on such a knob when the preset is applied.</summary>
    public List<int> Knobs { get; set; } = new();

    /// <summary>
    /// The default preset: applied when MAVC-NG starts, and what other presets return to when switched off again.
    /// Only one preset is the default.
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>When set, applying the preset sets every knob's own targets to where that knob is now, instead of the percentage.</summary>
    public bool FromKnobs { get; set; }

    /// <summary>A disabled preset keeps its settings but its hotkey is not registered. Switched from the tray menu.</summary>
    public bool Enabled { get; set; } = true;
}
