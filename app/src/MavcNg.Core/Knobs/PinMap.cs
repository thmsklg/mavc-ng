using System.Globalization;

namespace MavcNg.Core.Knobs;

/// <summary>
/// Which ESP32 pin each knob is wired to. The knob box stores the map and decides which pins a knob can use
/// (firmware/include/pin_config.h). It reports them with its live readings, the standard box's pins first, so the app
/// keeps no list of its own.
/// </summary>
public static class PinMap
{
    /// <summary>The highest pin number the frames can carry.</summary>
    private const int MaxPin = 99;

    /// <summary>"GPIO 36 (ADC1)".</summary>
    public static string Label(int pin) => $"GPIO {pin} ({(pin >= 32 ? "ADC1" : "ADC2")})";

    /// <summary>
    /// The map after knob <paramref name="knob"/> is given <paramref name="pin"/>: one pin per knob, none twice. A pin
    /// another knob already uses is swapped over to that knob (it gets this knob's old pin), and a knob without a pin yet
    /// gets the first free one of <paramref name="usable"/>. Knobs beyond the number of usable pins get none.
    /// </summary>
    public static int[] Choose(IReadOnlyList<int> current, int count, int knob, int pin, IReadOnlyList<int> usable)
    {
        count = Math.Min(count, usable.Count);
        if (knob >= count) return current.ToArray();
        var list = new int[count];
        for (int i = 0; i < count && i < current.Count; i++) list[i] = current[i];
        int old = list[knob];
        int other = Array.IndexOf(list, pin);
        if (other >= 0 && other != knob) list[other] = old;
        list[knob] = pin;
        for (int i = 0; i < list.Length; i++)
            if (list[i] == 0) list[i] = usable.First(p => !list.Contains(p));
        return list;
    }

    /// <summary>The standard pins for <paramref name="count"/> knobs: the first ones the box reports.</summary>
    public static int[] ForCount(int count, IReadOnlyList<int> usable) => usable.Take(count).ToArray();

    /// <summary>The frame the app sends to set the pins: "W,36,39,34#".</summary>
    public static string Format(IEnumerable<int> pins) => "W," + string.Join(',', pins) + "#";

    /// <summary>Reads a frame body such as "W,36,39,34" (without the '#'). False for anything else.</summary>
    public static bool TryParse(string body, out int[] pins)
    {
        pins = Array.Empty<int>();
        if (body.Length < 3 || body[0] != 'W' || body[1] != ',') return false;
        var list = new List<int>();
        foreach (string part in body[2..].Split(','))
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int pin) || pin > MaxPin || list.Contains(pin))
                return false;
            list.Add(pin);
        }
        pins = list.ToArray();
        return true;
    }

    /// <summary>
    /// Reads a live-reading frame body such as "R,36:54,39:0": the position in percent of every pin a knob can use, in the
    /// box's order. False for anything else.
    /// </summary>
    public static bool TryParseReadings(string body, out List<(int Pin, int Percent)> readings)
    {
        readings = new List<(int, int)>();
        if (body.Length < 3 || body[0] != 'R' || body[1] != ',') return false;
        foreach (string part in body[2..].Split(','))
        {
            string[] pair = part.Split(':');
            if (pair.Length != 2
                || !int.TryParse(pair[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pin) || pin > MaxPin
                || !int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value > 100
                || readings.Exists(r => r.Item1 == pin))
                return false;
            readings.Add((pin, value));
        }
        return true;
    }
}
