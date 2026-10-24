namespace MavcNg.Core.Knobs;

/// <summary>
/// Makes one potentiometer feel like the others. Cheap pots differ in travel, ends and taper, so each knob
/// gets its own correction, applied in this order:
///   1. Range: the measured minimum and maximum are stretched to 0..1 (so a pot that stops at 3 or 97 still reaches both ends).
///   2. Dead zone: a small slice at each end is removed, so the knob reaches exactly 0 and 100 without needing the last millimetre.
///      DeadZonePercent is the start; DeadZoneEndPercent is the end, or null for "the same as the start".
///   3. Curve: a response exponent bends the travel (below 1 = more sensitive at the start, above 1 = finer at the start).
/// With Off set, all of this is kept but not used: readings pass through unchanged until it is switched on again.
/// Measured is set by a sweep, so a knob that really reaches 0 and 100 still counts as calibrated.
/// </summary>
public readonly record struct Calibration(int Min, int Max, int DeadZonePercent = 0, double Curve = 1.0, int? DeadZoneEndPercent = null,
    bool Off = false, bool Measured = false)
{
    public const double MinCurve = 0.5;
    public const double MaxCurve = 2.0;
    public const int MaxDeadZonePercent = 10;

    public static Calibration Identity { get; } = new(KnobMath.RawMin, KnobMath.RawMax);

    /// <summary>True when the measured range is at least 10 steps wide and inside 0..100.</summary>
    public bool IsValid => Min >= KnobMath.RawMin && Max <= KnobMath.RawMax && Max - Min >= 10;

    /// <summary>The dead zone at the end of travel, in percent.</summary>
    public int EndDeadZone => Math.Clamp(DeadZoneEndPercent ?? DeadZonePercent, 0, MaxDeadZonePercent);

    /// <summary>True when the end dead zone follows the start one.</summary>
    public bool DeadZonesLinked => DeadZoneEndPercent is null;

    /// <summary>True when the knob was swept, or anything differs from the plain full range: a range, a dead zone or a curve.</summary>
    public bool IsCustomized => IsValid && (Measured || Min != KnobMath.RawMin || Max != KnobMath.RawMax
        || DeadZonePercent > 0 || EndDeadZone > 0 || Math.Abs(Curve - 1.0) > 0.005);

    /// <summary>Returns a copy with all values kept inside their allowed ranges.</summary>
    public Calibration Clamped() => this with
    {
        DeadZonePercent = Math.Clamp(DeadZonePercent, 0, MaxDeadZonePercent),
        DeadZoneEndPercent = DeadZoneEndPercent is int end ? Math.Clamp(end, 0, MaxDeadZonePercent) : null,
        Curve = Math.Clamp(Curve, MinCurve, MaxCurve),
    };

    /// <summary>Maps a measured value to 0..100 after range, dead zone and curve.</summary>
    public int Apply(int raw)
    {
        if (!IsValid || Off)
            return Math.Clamp(raw, KnobMath.RawMin, KnobMath.RawMax);

        double t = (raw - Min) / (double)(Max - Min);
        t = Math.Clamp(t, 0.0, 1.0);

        double start = Math.Clamp(DeadZonePercent, 0, MaxDeadZonePercent) / 100.0;
        double end = EndDeadZone / 100.0;
        if (start > 0 || end > 0)
            t = Math.Clamp((t - start) / (1.0 - start - end), 0.0, 1.0);

        double c = Math.Clamp(Curve, MinCurve, MaxCurve);
        if (Math.Abs(c - 1.0) > 1e-6)
            t = Math.Pow(t, c);

        return (int)Math.Round(t * KnobMath.RawMax);
    }

    /// <summary>Preview points for drawing the mapping: input position (0..1) against output (0..1).</summary>
    public IReadOnlyList<(double X, double Y)> PreviewPoints(int samples = 21)
    {
        var points = new List<(double, double)>(samples);
        for (int i = 0; i < samples; i++)
        {
            double x = i / (double)(samples - 1);
            int raw = Min + (int)Math.Round(x * (Max - Min));
            points.Add((x, Apply(raw) / (double)KnobMath.RawMax));
        }
        return points;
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

    /// <summary>How close to 0 or 100 counts as "an end": real pots often stop a little short.</summary>
    public const int EndZone = 20;

    /// <summary>True once the sweep has been near the bottom and near the top.</summary>
    public bool ReachedBothEnds => HasSamples && Min <= EndZone && Max >= KnobMath.RawMax - EndZone;

    /// <summary>True when the knob is at the lowest or highest point the sweep has seen.</summary>
    public bool IsAtAnEnd(int raw) => HasSamples && (raw <= Min + 2 || raw >= Max - 2);

    /// <summary>True when the knob has been turned back well away from both ends, as people do after a sweep.</summary>
    public bool IsBackInTheMiddle(int raw) => HasSamples && raw >= Min + 10 && raw <= Max - 10;

    /// <summary>
    /// True when a sweep is complete: the knob has been near both ends, and now either rests (still for a moment,
    /// <paramref name="resting"/>) or has been turned back towards the middle.
    /// </summary>
    public bool IsDone(int raw, bool resting) => ReachedBothEnds && (resting || IsBackInTheMiddle(raw));
}
