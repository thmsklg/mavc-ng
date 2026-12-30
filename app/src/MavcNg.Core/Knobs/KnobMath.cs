namespace MavcNg.Core.Knobs;

/// <summary>Conversions between a knob's raw value (0..100) and a volume level (0.0..1.0).</summary>
public static class KnobMath
{
    public const int RawMin = 0;
    public const int RawMax = 100;

    /// <summary>Converts a level in percent to a volume scalar.</summary>
    public static float ToVolume(int level) => Math.Clamp(level, RawMin, RawMax) / (float)RawMax;

    /// <summary>
    /// The level a knob position gives. A reversed knob is turned around here, once, so the slider, the percentage, the
    /// overlay and the volume always agree.
    /// </summary>
    public static int ToLevel(int position, bool reverse)
    {
        int clamped = Math.Clamp(position, RawMin, RawMax);
        return reverse ? RawMax - clamped : clamped;
    }
}
