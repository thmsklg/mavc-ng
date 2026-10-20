namespace MavcNg.Core.Knobs;

/// <summary>
/// Per-knob calibration: the physical minimum and maximum a knob actually reaches.
/// Real pots rarely hit exactly 0 and 100, so the measured range is stretched back to the full 0..100 scale.
/// </summary>
public readonly record struct Calibration(int Min, int Max)
{
    public static Calibration Identity { get; } = new(KnobMath.RawMin, KnobMath.RawMax);

    /// <summary>True when the range is usable: at least 10 steps wide, and within 0..100.</summary>
    public bool IsValid => Min >= KnobMath.RawMin && Max <= KnobMath.RawMax && Max - Min >= 10;

    /// <summary>Maps a measured value into the full 0..100 range. Values outside the measured range are clamped.</summary>
    public int Apply(int raw)
    {
        if (!IsValid)
            return Math.Clamp(raw, KnobMath.RawMin, KnobMath.RawMax);

        int scaled = (int)Math.Round((raw - Min) * (double)KnobMath.RawMax / (Max - Min));
        return Math.Clamp(scaled, KnobMath.RawMin, KnobMath.RawMax);
    }
}

/// <summary>Collects the lowest and highest values a knob reaches while the user sweeps it.</summary>
public sealed class CalibrationRecorder
{
    private int _min = int.MaxValue;
    private int _max = int.MinValue;

    public bool HasSamples => _max >= _min;

    public int Min => HasSamples ? _min : KnobMath.RawMin;

    public int Max => HasSamples ? _max : KnobMath.RawMax;

    public void Add(int raw)
    {
        int v = Math.Clamp(raw, KnobMath.RawMin, KnobMath.RawMax);
        if (v < _min) _min = v;
        if (v > _max) _max = v;
    }

    public Calibration Result() => new(Min, Max);
}
