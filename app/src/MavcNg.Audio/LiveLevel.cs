namespace MavcNg.Audio;

/// <summary>
/// How long the line of a live level is. Much music is as loud as it can be nearly all the time, so its peaks differ by only a
/// few decibels, and a plain scale would stand still. So the length follows the loudness, and a peak that stays below the
/// loudest of the last seconds shortens it further.
/// </summary>
public sealed class LiveLevel
{
    /// <summary>The quietest sound that is shown, in decibels below full loudness. Closer than for a microphone, so music moves it.</summary>
    private const double FloorDb = 40;

    /// <summary>This far below the recent loudest, in decibels, a peak is shortened the most.</summary>
    private const double DipDb = 6;

    /// <summary>What is left of the length then. Not 0, so a quiet part after a loud one can still be seen.</summary>
    private const double DipRest = 0.3;

    /// <summary>How fast the recent loudest is forgotten, in decibels per reading: about 3 a second.</summary>
    private const double ForgetDb = 0.15;

    /// <summary>How far the line falls between two readings, so it sinks instead of flickering.</summary>
    private const double Fall = 0.06;

    private double _loudestDb = double.NegativeInfinity;

    /// <summary>The length, 0 to 1.</summary>
    public double Value { get; private set; }

    /// <summary>Takes the loudness Windows measured (0..1): up at once, down step by step.</summary>
    public void Add(float peak)
    {
        double db = 20 * Math.Log10(Math.Max(peak, 0));   // silence is minus infinity
        _loudestDb = Math.Max(db, _loudestDb - ForgetDb);
        Value = Math.Max(LevelMeter.ToShare(peak, FloorDb) * Kept(_loudestDb - db), Math.Max(Value - Fall, 0));
    }

    /// <summary>The part of the length that is left this far below the recent loudest.</summary>
    private static double Kept(double belowDb) => 1 - (1 - DipRest) * Math.Clamp(belowDb / DipDb, 0, 1);

    public void Clear()
    {
        _loudestDb = double.NegativeInfinity;
        Value = 0;
    }
}
