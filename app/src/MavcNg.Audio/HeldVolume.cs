using System.Runtime.InteropServices;

namespace MavcNg.Audio;

/// <summary>
/// The level a knob keeps a microphone at, and the open device behind it. Windows reports changes on its own threads
/// while the knob sets new levels and the app lets the device go, so everything here happens one at a time, and nothing
/// touches the device after <see cref="Dispose"/>.
/// </summary>
public sealed class HeldVolume(Func<(float Level, bool Mute)> read, Action<float, bool> write, Action close) : IDisposable
{
    private readonly object _gate = new();
    private float _level;
    private bool _mute;
    private bool _keep;
    private bool _closed;

    /// <summary>What the knob wants now. Call it before the volume is set, so the knob's own change is not taken for another program's.</summary>
    public void Want(float level, bool mute, bool keep)
    {
        lock (_gate) (_level, _mute, _keep) = (level, mute, keep);
    }

    /// <summary>
    /// Puts the volume back when it is not what the knob wants now. Returns whether it had to. Only the volume is kept
    /// (and the mute of a knob at 0): someone muting the microphone by hand stays muted.
    /// </summary>
    public bool PutBack()
    {
        lock (_gate)
        {
            if (_closed || !_keep) return false;
            try
            {
                (float level, bool mute) = read();
                bool moved = _mute ? !mute : Math.Abs(level - _level) > 0.01f;
                if (moved) write(_level, _mute);
                return moved;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                return false;   // unplugged meanwhile
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
            close();
        }
    }
}
