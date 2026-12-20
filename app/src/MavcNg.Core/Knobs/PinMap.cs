using System.Globalization;

namespace MavcNg.Core.Knobs;

/// <summary>
/// Which ESP32 pin each knob is wired to. The list matches the firmware's (firmware/include/pin_config.h): the pins that
/// can be read as analog inputs without Wi-Fi. The board stores the map itself; the app only shows and changes it.
/// </summary>
public static class PinMap
{
    /// <summary>The pins a knob can use: ADC1 first, then ADC2 (usable because the firmware does not use Wi-Fi).</summary>
    public static IReadOnlyList<int> Allowed { get; } = new[] { 32, 33, 34, 35, 36, 39, 25, 26, 27, 14, 13, 4 };

    /// <summary>The pins of the standard knob box, in knob order.</summary>
    public static IReadOnlyList<int> Defaults { get; } = new[] { 36, 39, 34, 35, 32 };

    /// <summary>"GPIO 36 (ADC1)".</summary>
    public static string Label(int pin) => $"GPIO {pin} ({(pin >= 32 ? "ADC1" : "ADC2")})";

    /// <summary>
    /// The map after knob <paramref name="knob"/> is given <paramref name="pin"/>: always exactly <paramref name="count"/>
    /// pins, none twice. A pin another knob already uses is swapped over to that knob (it gets this knob's old pin), and a
    /// knob without a pin yet gets the first one that is free.
    /// </summary>
    public static int[] Choose(IReadOnlyList<int> current, int count, int knob, int pin)
    {
        var list = new int[count];
        for (int i = 0; i < count && i < current.Count; i++) list[i] = current[i];
        int old = list[knob];
        int other = Array.IndexOf(list, pin);
        if (other >= 0 && other != knob) list[other] = old;
        list[knob] = pin;
        return Fill(list);
    }

    /// <summary>The standard pins for <paramref name="count"/> knobs; knobs beyond the fifth get the next free pin.</summary>
    public static int[] ForCount(int count)
    {
        var list = new int[count];
        for (int i = 0; i < count && i < Defaults.Count; i++) list[i] = Defaults[i];
        return Fill(list);
    }

    private static int[] Fill(int[] list)
    {
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] != 0) continue;
            list[i] = Defaults.Concat(Allowed).First(p => !list.Contains(p));
        }
        return list;
    }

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
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int pin) || !Allowed.Contains(pin) || list.Contains(pin))
                return false;
            list.Add(pin);
        }
        pins = list.ToArray();
        return true;
    }

    /// <summary>Reads a live-reading frame body such as "R,36:54,39:0": each pin's position in percent. False for anything else.</summary>
    public static bool TryParseReadings(string body, out Dictionary<int, int> readings)
    {
        readings = new Dictionary<int, int>();
        if (body.Length < 3 || body[0] != 'R' || body[1] != ',') return false;
        foreach (string part in body[2..].Split(','))
        {
            string[] pair = part.Split(':');
            if (pair.Length != 2
                || !int.TryParse(pair[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pin) || !Allowed.Contains(pin)
                || !int.TryParse(pair[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value > 100)
                return false;
            readings[pin] = value;
        }
        return true;
    }
}
