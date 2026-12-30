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
/// Firmware before protocol version 4 sends percent, later firmware raw readings. The two look alike, so the parser
/// reads the version reply ("V,4#") from the same stream and returns no knob frames before it knows which it is.
/// Use one parser per connection.
/// </summary>
public sealed class FrameParser
{
    public const char FrameEnd = '#';
    public const char Separator = ',';
    public const int MaxFrameLength = 16;

    /// <summary>The first protocol version whose knob frames carry raw readings.</summary>
    public const int RawProtocolVersion = 4;

    private const int TailLength = 6;   // "V,999"

    private readonly StringBuilder _tail = new();   // the last characters, kept even through noise that overflows
    private int? _version;

    private readonly StringBuilder _buffer = new();
    private bool _overflowed;

    /// <summary>For a box that never answers who it is: its frames are read as percent.</summary>
    public void AssumePercent() => _version ??= 1;

    /// <summary>Feeds text and returns every complete, valid frame found in it, as raw readings.</summary>
    public IReadOnlyList<KnobFrame> Feed(string chunk)
    {
        var frames = new List<KnobFrame>();
        foreach (char c in chunk)
        {
            if (c == FrameEnd)
            {
                if (TryParseVersion(_tail.ToString(), out int version))
                    _version = version;
                else if (!_overflowed && _version is int known && TryParse(_buffer.ToString(), out var frame, known))
                    frames.Add(frame);
                _tail.Clear();
                _buffer.Clear();
                _overflowed = false;
                continue;
            }

            _tail.Append(c);
            if (_tail.Length > TailLength) _tail.Remove(0, 1);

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

    private static bool TryParseVersion(string tail, out int version)
    {
        version = 0;
        int at = tail.LastIndexOf("V,", StringComparison.Ordinal);
        return at >= 0 && int.TryParse(tail.AsSpan(at + 2), NumberStyles.None, CultureInfo.InvariantCulture, out version);
    }

    /// <summary>
    /// Parses one frame body such as "A,2314" from a box with this protocol version. Returns false for anything invalid.
    /// </summary>
    public static bool TryParse(string body, out KnobFrame frame, int version = RawProtocolVersion)
    {
        frame = default;
        if (body.Length < 3 || body[1] != Separator)
            return false;

        char letter = body[0];
        if (letter < 'A' || letter > 'P')
            return false;

        if (!int.TryParse(body.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            return false;

        bool raw = version >= RawProtocolVersion;
        if (value < 0 || value > (raw ? KnobMath.RawMax : KnobMath.LevelMax))
            return false;

        frame = new KnobFrame(letter - 'A', raw ? value : KnobMath.FromPercent(value));
        return true;
    }
}
