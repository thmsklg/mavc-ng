namespace MavcNg.Core.Config;

/// <summary>
/// A preset: turns the chosen knobs, and sets the chosen targets, to one level on demand. Its global hotkey switches it
/// on, and the next press puts everything back. For example a game turned down during a boss fight so teammates can be heard.
/// </summary>
public sealed class PresetConfig
{
    public string Name { get; set; } = "New preset";

    /// <summary>The level its knobs are turned to and its targets are set to, 0 to 100.</summary>
    public int Percent { get; set; } = 10;

    /// <summary>Global hotkey such as "Ctrl+Alt+B". Empty when none is set.</summary>
    public string Hotkey { get; set; } = "";

    public List<TargetEntry> Targets { get; set; } = new();

    /// <summary>Whole knobs this preset sets (0-based): everything on such a knob when the preset is applied.</summary>
    public List<int> Knobs { get; set; } = new();

    /// <summary>No longer used: the old "default preset". Kept so older files still load.</summary>
    public bool IsDefault { get; set; }

    /// <summary>No longer used: the old "knob positions" preset. Kept so older files still load.</summary>
    public bool FromKnobs { get; set; }

    /// <summary>A disabled preset keeps its settings but its hotkey is not registered. Switched from the tray menu.</summary>
    public bool Enabled { get; set; } = true;
}
