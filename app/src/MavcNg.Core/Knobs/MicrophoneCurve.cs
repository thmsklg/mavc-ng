namespace MavcNg.Core.Knobs;

/// <summary>
/// How a knob drives a microphone when gain is on. Halfway is normal (0 dB, the microphone's own level):
///   0           mutes the microphone,
///   0 .. 50 %   goes from quiet to normal (0 .. 100 % of the normal signal),
///   50 .. 100 % adds gain on top, up to 200 % of the normal signal (+6 dB).
/// Windows only offers the gain a microphone's driver allows. Each value is kept inside the device's own
/// dB range, so a microphone that cannot go above normal simply stays at normal in the upper half.
/// </summary>
public static class MicrophoneCurve
{
    /// <summary>The most the upper half adds: 200 % of the normal signal.</summary>
    public static readonly double MaxGainDb = 20 * Math.Log10(2);   // +6.02 dB

    /// <summary>
    /// The level in dB for a knob position (0..1), inside the device's range <paramref name="minDb"/>..<paramref name="maxDb"/>.
    /// Returns null at 0, which means mute.
    /// </summary>
    public static double? TargetDb(double knob, double minDb, double maxDb)
    {
        knob = Math.Clamp(knob, 0, 1);
        if (knob <= 0.005) return null;

        double normal = Math.Clamp(0, minDb, maxDb);
        if (knob <= 0.5)
        {
            // Lower half: the share of the normal signal, as an amplitude (25 % of the knob = half the signal).
            double share = knob / 0.5;
            return Math.Clamp(20 * Math.Log10(share), minDb, normal);
        }

        // Upper half: from the normal signal up to twice the signal.
        double factor = 1 + (knob - 0.5) / 0.5;
        return Math.Clamp(20 * Math.Log10(factor), normal, Math.Max(normal, Math.Min(maxDb, MaxGainDb)));
    }

    /// <summary>The most gain above normal this device allows within the curve, in dB (0 when it has none).</summary>
    public static double AvailableGainDb(double minDb, double maxDb) =>
        Math.Max(0, Math.Min(maxDb, MaxGainDb) - Math.Clamp(0, minDb, maxDb));
}
