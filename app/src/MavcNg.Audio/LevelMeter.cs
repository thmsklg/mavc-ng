namespace MavcNg.Audio;

/// <summary>
/// Holds the latest loudness of one microphone as a percentage. A reading older than <see cref="StaleMs"/> counts as
/// silence, so a microphone that stopped delivering does not stay stuck on its last value.
/// </summary>
public sealed class LevelMeter
{
    /// <summary>How long a reading stays valid.</summary>
    public const long StaleMs = 600;

    private float _peak;
    private long _at = long.MinValue;

    /// <summary>Stores a reading (0..1) taken at <paramref name="nowMs"/>.</summary>
    public void Set(float peak, long nowMs)
    {
        _peak = Math.Clamp(peak, 0f, 1f);
        _at = nowMs;
    }

    /// <summary>The loudness in percent at <paramref name="nowMs"/>; 0 when there is no recent reading.</summary>
    public int Percent(long nowMs) => _at == long.MinValue || nowMs - _at > StaleMs ? 0 : (int)Math.Round(_peak * 100);

    public void Clear() => _at = long.MinValue;
}
