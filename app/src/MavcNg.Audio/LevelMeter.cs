namespace MavcNg.Audio;

/// <summary>
/// The loudness of one microphone as a percentage, on a decibel scale like other sound meters: a quiet voice is already
/// clearly above 0. Sound arrives in many tiny pieces, so the loudest of the last moments counts, not the latest piece.
/// A reading older than <see cref="StaleMs"/> counts as silence, so a microphone that stopped delivering does not stay
/// stuck on its last value.
/// </summary>
public sealed class LevelMeter
{
    /// <summary>How long a reading stays valid.</summary>
    public const long StaleMs = 600;

    /// <summary>The loudest piece is shown for one to two of these.</summary>
    public const long WindowMs = 150;

    /// <summary>The quietest sound that is shown, in decibels below full loudness.</summary>
    public const double FloorDb = 60;

    /// <summary>From here on something is being heard: above the noise of a quiet room, below a quiet voice.</summary>
    public const int HeardPercent = 40;

    private float _loudest;
    private float _before;
    private long _start;
    private long _at = long.MinValue;

    /// <summary>Stores a reading (0..1) taken at <paramref name="nowMs"/>.</summary>
    public void Set(float peak, long nowMs)
    {
        if (_at == long.MinValue || nowMs - _start >= WindowMs)
        {
            _before = _at != long.MinValue && nowMs - _start < 2 * WindowMs ? _loudest : 0;
            _loudest = 0;
            _start = nowMs;
        }
        _loudest = Math.Max(_loudest, Math.Clamp(peak, 0f, 1f));
        _at = nowMs;
    }

    /// <summary>The loudness in percent at <paramref name="nowMs"/>; 0 when there is no recent reading.</summary>
    public int Percent(long nowMs) =>
        _at == long.MinValue || nowMs - _at > StaleMs ? 0 : ToPercent(Math.Max(_loudest, _before));

    /// <summary>A loudness of 0..1 as 0..100 %, in even steps of decibels.</summary>
    public static int ToPercent(float peak) =>
        peak <= 0 ? 0 : (int)Math.Round(Math.Clamp((20 * Math.Log10(peak) + FloorDb) / FloorDb, 0, 1) * 100);

    public void Clear() => _at = long.MinValue;
}
