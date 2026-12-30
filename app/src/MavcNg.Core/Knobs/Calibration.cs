namespace MavcNg.Core.Knobs;

/// <summary>
/// Makes one potentiometer feel like the others. Cheap pots differ in travel, ends and taper, so each knob
/// gets its own correction, applied in this order:
///   1. Range: the measured minimum and maximum are stretched to 0..1 (so a pot that stops at 3 or 97 still reaches both ends).
///   2. Dead zone: a small slice at each end is removed, so the knob reaches exactly 0 and 100 without needing the last millimetre.
///      DeadZonePercent is the start; DeadZoneEndPercent is the end, or null for "the same as the start".
///   3. Middle: the position that looks like the middle on the box becomes 50%; the half below and the half above are
///      stretched to fit. A pot seldom reads 50 there, and the knob cap seldom sits exactly straight.
///   4. Curve: a response exponent bends the travel (below 1 = more sensitive at the start, above 1 = finer at the start).
/// The curve bends on purpose, so with one set the middle no longer gives 50%.
/// With Off set, all of this is kept but not used: readings pass through unchanged until it is switched on again.
/// Measured is set by a sweep, so a knob that really reaches 0 and 100 still counts as calibrated.
/// </summary>
public readonly record struct Calibration(int Min, int Max, int DeadZonePercent = 0, double Curve = 1.0, int? DeadZoneEndPercent = null,
    bool Off = false, bool Measured = false, int? Mid = null)
{
    public const double MinCurve = 0.5;
    public const double MaxCurve = 2.0;
    public const int MaxDeadZonePercent = 10;

    /// <summary>How far from both ends of the range the middle must be, in percent of it. Further than any dead zone reaches.</summary>
    public const int MidMarginPercent = MaxDeadZonePercent + 2;

    public static Calibration Identity { get; } = new(KnobMath.RawMin, KnobMath.RawMax);

    /// <summary>True when the measured range is at least about 10% of the travel wide and inside 0..4095.</summary>
    public bool IsValid => Min >= KnobMath.RawMin && Max <= KnobMath.RawMax && Max - Min >= 10 * KnobMath.RawPerPercent;

    /// <summary>True when a reading can be this knob's middle: well inside its range, not at one of the ends.</summary>
    public bool CanBeMiddle(int raw)
    {
        double margin = (Max - Min) * MidMarginPercent / 100.0;
        return IsValid && raw >= Min + margin && raw <= Max - margin;
    }

    /// <summary>True when the middle was set and fits the range.</summary>
    public bool HasMiddle => Mid is int mid && CanBeMiddle(mid);

    /// <summary>The dead zone at the end of travel, in percent.</summary>
    public int EndDeadZone => Math.Clamp(DeadZoneEndPercent ?? DeadZonePercent, 0, MaxDeadZonePercent);

    /// <summary>True when the end dead zone follows the start one.</summary>
    public bool DeadZonesLinked => DeadZoneEndPercent is null;

    /// <summary>True when the knob was swept, or anything differs from the plain full range: a range, a dead zone or a curve.</summary>
    public bool IsCustomized => IsValid && (Measured || Min != KnobMath.RawMin || Max != KnobMath.RawMax
        || HasMiddle || DeadZonePercent > 0 || EndDeadZone > 0 || Math.Abs(Curve - 1.0) > 0.005);

    /// <summary>Returns a copy with all values kept inside their allowed ranges.</summary>
    public Calibration Clamped() => this with
    {
        DeadZonePercent = Math.Clamp(DeadZonePercent, 0, MaxDeadZonePercent),
        DeadZoneEndPercent = DeadZoneEndPercent is int end ? Math.Clamp(end, 0, MaxDeadZonePercent) : null,
        Curve = Math.Clamp(Curve, MinCurve, MaxCurve),
        Mid = HasMiddle ? Mid : null,
    };

    /// <summary>True when readings are used as they come: not calibrated, switched off or not usable.</summary>
    private bool PassesThrough => Off || !IsValid || !IsCustomized;

    /// <summary>Maps a raw reading to 0..100 after range, dead zone, middle and curve.</summary>
    public int Apply(int raw) => PassesThrough ? KnobMath.ToPercent(raw) : (int)Math.Round(Shape(raw) * KnobMath.LevelMax);

    /// <summary>The same as <see cref="Apply"/>, not rounded: 0 to 1.</summary>
    private double Map(double raw) => PassesThrough ? Math.Clamp(raw / KnobMath.RawFull, 0.0, 1.0) : Shape(raw);

    /// <summary>
    /// The calibrated mapping, for a knob that does not pass through. That check is left to the caller, so that it
    /// runs only once per reading.
    /// </summary>
    private double Shape(double raw)
    {
        double t = Travel(raw);
        if (HasMiddle)
        {
            double middle = Travel(Mid!.Value);
            t = t < middle ? t / middle * 0.5 : 0.5 + (t - middle) / (1.0 - middle) * 0.5;
        }

        double c = Math.Clamp(Curve, MinCurve, MaxCurve);
        if (Math.Abs(c - 1.0) > 1e-6)
            t = Math.Pow(t, c);

        return t;
    }

    /// <summary>How far along its travel a reading is, 0 to 1: the range stretched, the dead zones taken off.</summary>
    private double Travel(double raw)
    {
        // A range that ends at full scale still reaches 100% where an uncalibrated knob does.
        double t = Math.Clamp((raw - Min) / (double)(Math.Min(Max, KnobMath.RawFull) - Min), 0.0, 1.0);
        double start = Math.Clamp(DeadZonePercent, 0, MaxDeadZonePercent) / 100.0;
        double end = EndDeadZone / 100.0;
        return Math.Clamp((t - start) / (1.0 - start - end), 0.0, 1.0);
    }

    /// <summary>Preview points for drawing the mapping: input position (0..1) against output (0..1).</summary>
    public IReadOnlyList<(double X, double Y)> PreviewPoints(int samples = 21)
    {
        var points = new List<(double, double)>(samples);
        for (int i = 0; i < samples; i++)
        {
            double x = i / (double)(samples - 1);
            points.Add((x, Map(Min + x * (Max - Min))));
        }
        return points;
    }
}

/// <summary>
/// Measures one knob: first its middle, then all the way down, then all the way up.
/// Nothing here knows that an end was reached: a pot that stops at 95 looks the same as one that is not turned fully yet.
/// The middle is known first, so what can be told is which side of it the knob is on, and how far.
/// Turning further after a step has ended still counts, because the lowest and highest readings are kept to the last.
/// </summary>
public sealed class CalibrationRecorder
{
    /// <summary>How far from the middle, in steps of the reading, counts as turned at all.</summary>
    public const int MinTurn = 10 * KnobMath.RawPerPercent;

    private int? _down;

    /// <summary>Starts with the knob at its middle.</summary>
    public CalibrationRecorder(int middle)
    {
        Middle = Min = Max = Clamp(middle);
    }

    public int Middle { get; }

    /// <summary>The lowest reading so far.</summary>
    public int Min { get; private set; }

    /// <summary>The highest reading so far.</summary>
    public int Max { get; private set; }

    /// <summary>Takes a reading while the knob is turned.</summary>
    public void Add(int raw)
    {
        Min = Math.Min(Min, Clamp(raw));
        Max = Math.Max(Max, Clamp(raw));
    }

    /// <summary>The knob is all the way down.</summary>
    public void MarkDown(int raw)
    {
        Add(raw);
        _down = Clamp(raw);
    }

    /// <summary>
    /// True when the knob is clearly off its middle, and after <see cref="MarkDown"/> on the other side of it than it was then.
    /// "Down" can be the high readings: the pot may be wired the other way round.
    /// </summary>
    public bool IsTurned(int raw)
    {
        int side = Side(raw);
        return side != 0 && (_down is not int down || side == -Side(down));
    }

    /// <summary>True when the knob is turned the way this step asks for, and more than halfway from its middle to the end of the scale.</summary>
    public bool IsNearEnd(int raw)
    {
        int end = raw < Middle ? KnobMath.RawMin : KnobMath.RawMax;
        return IsTurned(raw) && Math.Abs(raw - Middle) * 2 > Math.Abs(end - Middle);
    }

    /// <summary>The knob is all the way up. Null when it was not turned to both sides of its middle.</summary>
    public (int Min, int Max, int Middle)? Finish(int raw)
    {
        Add(raw);
        return _down is int down && Side(down) != 0 && IsTurned(raw) && new Calibration(Min, Max).CanBeMiddle(Middle) ? (Min, Max, Middle) : null;
    }

    /// <summary>-1 below the middle, 1 above it, 0 about there.</summary>
    private int Side(int raw) => Math.Abs(raw - Middle) < MinTurn ? 0 : Math.Sign(raw - Middle);

    private static int Clamp(int raw) => Math.Clamp(raw, KnobMath.RawMin, KnobMath.RawMax);
}
