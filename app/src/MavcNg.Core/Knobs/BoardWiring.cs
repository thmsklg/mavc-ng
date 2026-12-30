using System.Globalization;

namespace MavcNg.Core.Knobs;

/// <summary>
/// How the knob box is wired: the wiring in use, the one it seems to have, and the name of every wiring its firmware knows.
/// The list lives in the firmware (firmware/include/pin_config.h), so the app needs no change for a new one.
/// </summary>
public sealed record BoardWiring(int Used, int Detected, IReadOnlyList<string> Names)
{
    /// <summary>True when the wiring in use is not the one the box seems to have.</summary>
    public bool Mismatch => Used != Detected;

    /// <summary>The frame that chooses a wiring.</summary>
    public static string Format(int wiring) => $"T,{wiring}#";

    /// <summary>Reads a frame body such as "T,0,1,Standard,D1 mini". False for anything else.</summary>
    public static bool TryParse(string body, out BoardWiring wiring)
    {
        wiring = new BoardWiring(0, 0, Array.Empty<string>());
        string[] parts = body.Split(',');
        if (parts.Length < 4 || parts[0] != "T") return false;
        string[] names = parts[3..];
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int used) || used >= names.Length
            || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int detected) || detected >= names.Length
            || names.Any(string.IsNullOrWhiteSpace))
            return false;
        wiring = new BoardWiring(used, detected, names);
        return true;
    }
}
