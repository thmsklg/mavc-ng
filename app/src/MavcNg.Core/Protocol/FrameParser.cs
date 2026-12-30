using System.Globalization;
using System.Text;
using MavcNg.Core.Knobs;

namespace MavcNg.Core.Protocol;

/// <summary>A decoded knob update: knob index (0-based) and the raw ADC reading, 0..4095.</summary>
public readonly record struct KnobFrame(int KnobIndex, int Value);

/// <summary>
/// Incremental parser for the "letter,value#" stream sent by the knob box.
/// Feed it arbitrary chunks as they arrive from the serial port; it returns complete frames.
/// Malformed frames are dropped, and the parser always resynchronises at the next '#',
/// so a corrupted byte can never stall the stream.
/// The case of the knob letter says what the value is: "A,57#" is percent (MAVC, and protocol versions 1 to 3 here),
/// "a,2314#" a raw reading. An app that only knows percent ignores the lowercase frames instead of misreading them.
/// </summary>
public sealed class FrameParser
{
    public const char FrameEnd = '#';
    public const char Separator = ',';
    public const int MaxFrameLength = 16;

    private readonly StringBuilder _buffer = new();
    private bool _overflowed;

    /// <summary>Feeds text and returns every complete, valid frame found in it, as raw readings.</summary>
    public IReadOnlyList<KnobFrame> Feed(string chunk)
    {
        var frames = new List<KnobFrame>();
        foreach (char c in chunk)
        {
            if (c == FrameEnd)
            {
                if (!_overflowed && TryParse(_buffer.ToString(), out var frame))
                    frames.Add(frame);
                _buffer.Clear();
                _overflowed = false;
                continue;
            }

            if (_overflowed)
                continue;

            if (_buffer.Length >= MaxFrameLength)
            {
                // Too long to be a valid frame: discard everything up to the next '#'.
                _overflowed = true;
                _buffer.Clear();
                continue;
            }

            _buffer.Append(c);
        }
        return frames;
    }

    /// <summary>
    /// Parses one frame body such as "a,2314" (raw) or "A,57" (percent). Returns false for anything invalid.
    /// </summary>
    public static bool TryParse(string body, out KnobFrame frame)
    {
        frame = default;
        if (body.Length < 3 || body[1] != Separator)
            return false;

        char letter = body[0];
        bool raw = letter is >= 'a' and <= 'p';
        if (!raw && letter is not (>= 'A' and <= 'P'))
            return false;

        if (!int.TryParse(body.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            return false;

        if (value < 0 || value > (raw ? KnobMath.RawMax : KnobMath.LevelMax))
            return false;

        frame = new KnobFrame(letter - (raw ? 'a' : 'A'), raw ? value : KnobMath.FromPercent(value));
        return true;
    }
}
