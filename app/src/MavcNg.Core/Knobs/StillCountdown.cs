namespace MavcNg.Core.Knobs;

/// <summary>
/// Counts down while the knobs stand still. It waits a moment first, so taking a new grip does not start it, and any
/// movement starts it over.
/// </summary>
public sealed class StillCountdown
{
    /// <summary>How long the knobs must stand still before the countdown shows.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(0.5);

    /// <summary>How long the countdown itself takes.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(1.5);

    /// <summary>A reading this far from where the knob came to rest is a movement; less is the pot's own wobble.</summary>
    public const int MinMove = 2 * KnobMath.RawPerPercent;

    private int[] _rest = Array.Empty<int>();
    private TimeSpan? _since;

    /// <summary>What is left of the countdown, 1 to 0. Null while there is none.</summary>
    public double? Left { get; private set; }

    public bool IsOver => Left <= 0;

    public void Reset()
    {
        _since = null;
        Left = null;
    }

    /// <summary>Takes the readings of all knobs at this time.</summary>
    public void Update(TimeSpan now, IReadOnlyList<int> readings)
    {
        bool moved = readings.Count != _rest.Length || readings.Where((r, i) => Math.Abs(r - _rest[i]) >= MinMove).Any();
        if (_since is null || moved)
        {
            _rest = readings.ToArray();
            _since = now;
        }
        TimeSpan counting = now - _since.Value - Wait;
        Left = counting < TimeSpan.Zero ? null : Math.Max(0, 1 - counting / Length);
    }
}
