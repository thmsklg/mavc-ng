namespace MavcNg.Core.Knobs;

/// <summary>
/// Conversions between a knob's raw ADC reading (0..4095), its position and level in percent (0..100) and a volume
/// (0.0..1.0).
/// </summary>
public static class KnobMath
{
    public const int RawMin = 0;
    public const int RawMax = 4095;

    public const int LevelMax = 100;

    /// <summary>The lowest reading that counts as 100%: a real pot seldom reads full scale.</summary>
    public const int RawFull = 4055;

    /// <summary>About one percent of a knob's travel, in raw counts.</summary>
    public const int RawPerPercent = 40;

    /// <summary>The position of an uncalibrated knob. The same mapping as KnobFilter::map in the firmware.</summary>
    public static int ToPercent(int raw) => Math.Min(Math.Clamp(raw, RawMin, RawMax) * (LevelMax + 1) / RawMax, LevelMax);

    /// <summary>Where a reading lies between the lowest and the highest, 0 to 1. For drawing it.</summary>
    public static double ToShare(int raw) => (Math.Clamp(raw, RawMin, RawMax) - RawMin) / (double)(RawMax - RawMin);

    /// <summary>
    /// A reading in the middle of those that give this percentage. For older firmware, which sends percent, and for
    /// calibrations saved in percent.
    /// </summary>
    public static int FromPercent(int percent)
    {
        if (percent <= 0) return RawMin;
        if (percent >= LevelMax) return RawMax;
        return (int)Math.Round((percent + 0.5) * RawMax / (LevelMax + 1));
    }

    /// <summary>Converts a level in percent to a volume scalar.</summary>
    public static float ToVolume(int level) => Math.Clamp(level, 0, LevelMax) / (float)LevelMax;

    /// <summary>
    /// The level a knob position (percent) gives. A reversed knob is turned around here, once, so the slider, the
    /// percentage, the overlay and the volume always agree.
    /// </summary>
    public static int ToLevel(int position, bool reverse)
    {
        int clamped = Math.Clamp(position, 0, LevelMax);
        return reverse ? LevelMax - clamped : clamped;
    }
}
