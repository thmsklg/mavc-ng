namespace MavcNg.Core.Knobs;

/// <summary>
/// How a knob drives a microphone when gain is on. Halfway is the microphone at 100 % in Windows:
///   0           mutes the microphone,
///   0 .. 50 %   is the Windows volume 0 .. 100 %,
///   50 .. 100 % keeps Windows at 100 % and adds gain on top, up to 200 % of the signal (+6 dB).
/// Windows itself cannot go above 100 %, so the gain needs a processing stage on the microphone
/// (Equalizer APO). Without one, the upper half stays at 100 %.
/// </summary>
public static class MicrophoneCurve
{
    /// <summary>The most the upper half adds: 200 % of the signal.</summary>
    public static readonly double MaxGainDb = 20 * Math.Log10(2);   // +6.02 dB

    /// <summary>What a knob position (0..1) asks of the microphone.</summary>
    public readonly record struct Setting(bool Mute, double WindowsVolume, double GainDb);

    public static Setting Map(double knob)
    {
        knob = Math.Clamp(knob, 0, 1);
        if (knob <= 0.005) return new Setting(true, 0, 0);
        if (knob <= 0.5) return new Setting(false, knob / 0.5, 0);
        // Upper half: from 100 % to twice the signal, even in loudness steps along the way.
        double factor = 1 + (knob - 0.5) / 0.5;
        return new Setting(false, 1, 20 * Math.Log10(factor));
    }
}
