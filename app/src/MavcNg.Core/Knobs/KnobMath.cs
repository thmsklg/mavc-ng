namespace MavcNg.Core.Knobs;

/// <summary>Conversions between a knob's raw value (0..100) and a volume level (0.0..1.0).</summary>
public static class KnobMath
{
    public const int RawMin = 0;
    public const int RawMax = 100;

    /// <summary>Converts a raw knob value to a volume scalar, optionally inverting the knob.</summary>
    public static float ToVolume(int raw, bool reverse)
    {
        int clamped = Math.Clamp(raw, RawMin, RawMax);
        float level = clamped / (float)RawMax;
        return reverse ? 1f - level : level;
    }

    /// <summary>Number of filled bar segments (0..4) for a compact on-screen meter.</summary>
    public static int MeterSegments(int raw)
    {
        int clamped = Math.Clamp(raw, RawMin, RawMax);
        if (clamped == 0)
            return 0;
        return Math.Max(1, (int)Math.Round(clamped / (double)RawMax * 4));
    }
}
