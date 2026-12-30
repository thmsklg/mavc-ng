using System.Text;

namespace MavcNg.Core.Protocol;

/// <summary>
/// Keeps the last messages the knob box sent, exactly as they came, for the debug view. A message ends at '#' or at a
/// line break, so the board's boot messages show too. Safe to fill from the reader thread and read from another.
/// </summary>
public sealed class SerialLog
{
    public const int MaxLines = 100;
    public const int MaxLineLength = 120;

    private readonly object _lock = new();
    private readonly LinkedList<string> _lines = new();
    private readonly StringBuilder _partial = new();
    private bool _changed;

    public void Add(string chunk)
    {
        lock (_lock)
        {
            foreach (char c in chunk)
            {
                if (c is '\r' or '\n')
                {
                    EndLine();
                    continue;
                }
                _partial.Append(c);
                if (c == FrameParser.FrameEnd || _partial.Length >= MaxLineLength)
                    EndLine();
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _lines.Clear();
            _partial.Clear();
            _changed = true;
        }
    }

    /// <summary>True once after something was added or cleared.</summary>
    public bool TakeChanged()
    {
        lock (_lock)
        {
            bool changed = _changed;
            _changed = false;
            return changed;
        }
    }

    /// <summary>The messages, one per line, the newest first.</summary>
    public string Text
    {
        get
        {
            lock (_lock) return string.Join(Environment.NewLine, _lines);
        }
    }

    private void EndLine()
    {
        if (_partial.Length == 0) return;
        _lines.AddFirst(_partial.ToString());
        if (_lines.Count > MaxLines) _lines.RemoveLast();
        _partial.Clear();
        _changed = true;
    }
}
