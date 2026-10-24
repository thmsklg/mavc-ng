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
}
