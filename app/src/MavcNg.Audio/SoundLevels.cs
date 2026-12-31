using System.Diagnostics;
using System.Runtime.InteropServices;
using MavcNg.Core.Knobs;
using NAudio.CoreAudioApi;

namespace MavcNg.Audio;

/// <summary>
/// How loud the targets of the knobs are right now, for the live level on the knob cards. It only reads what Windows measures
/// anyway: no sound is recorded, and a microphone is not opened. So a microphone shows a level only while a program uses it.
/// The programs and devices are looked up every <see cref="LookUpEvery"/> and kept in between, because that is the slow part.
/// Not for several threads at once: one reads, and disposes it.
/// </summary>
public sealed class SoundLevels : IDisposable
{
    private static readonly TimeSpan LookUpEvery = TimeSpan.FromSeconds(2);

    private sealed record Source(string Name, AudioMeterInformation Meter, IDisposable Owner);

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly List<Source> _apps = new();
    private readonly List<Source> _microphones = new();
    private Source? _speakers;
    private string? _defaultMicrophone;
    private long _lookedUp;

    /// <summary>
    /// The loudest thing each knob controls, 0 to 1, in the order given. <paramref name="claimed"/> lists the programs
    /// with their own knob, which "Other apps" skips.
    /// </summary>
    public float[] Read(IReadOnlyList<IReadOnlyList<KnobTarget>> knobs, IReadOnlySet<string> claimed)
    {
        if (_lookedUp == 0 || Stopwatch.GetElapsedTime(_lookedUp) >= LookUpEvery) LookUp();
        // Each program and device is read once, also when several knobs control it.
        var apps = _apps.Select(source => (source.Name, Peak: PeakOf(source.Meter))).ToList();
        var microphones = _microphones.Select(source => (source.Name, Peak: PeakOf(source.Meter))).ToList();
        float speakers = _speakers is null ? 0 : PeakOf(_speakers.Meter);
        return knobs.Select(targets => targets.Select(Loudness).DefaultIfEmpty(0).Max()).ToArray();

        float Loudness(KnobTarget target)
        {
            if (target.Kind == TargetKind.Master) return speakers;
            if (AudioMixer.AppsOf(target, claimed, AudioMixer.ForegroundProcessName) is { } isApp) return Loudest(apps, isApp);
            return AudioMixer.MicrophonesOf(target, () => _defaultMicrophone) is { } isMicrophone ? Loudest(microphones, isMicrophone) : 0;
        }
    }

    private static float Loudest(IEnumerable<(string Name, float Peak)> sources, Func<string, bool> matches) =>
        sources.Where(source => matches(source.Name)).Select(source => source.Peak).DefaultIfEmpty(0).Max();

    /// <summary>What Windows measures now, 0 to 1. A program that ended or a device that was unplugged is silent.</summary>
    private static float PeakOf(AudioMeterInformation meter)
    {
        try { return Math.Clamp(meter.MasterPeakValue, 0, 1); }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { return 0; }
    }

    private void LookUp()
    {
        Forget();
        _lookedUp = Stopwatch.GetTimestamp();
        try
        {
            MMDevice speakers = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            _speakers = new Source(speakers.FriendlyName, speakers.AudioMeterInformation, speakers);
            var sessions = speakers.AudioSessionManager.Sessions;
            for (int i = 0; i < sessions.Count; i++)
            {
                AudioSessionControl session = sessions[i];
                if (AudioMixer.SessionName(session) is { } name) _apps.Add(new Source(name, session.AudioMeterInformation, session));
                else session.Dispose();
            }
        }
        catch (COMException) { /* no speakers right now */ }
        try
        {
            foreach (MMDevice mic in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                _microphones.Add(new Source(mic.FriendlyName, mic.AudioMeterInformation, mic));
            using MMDevice standard = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            _defaultMicrophone = standard.FriendlyName;
        }
        catch (COMException) { /* no microphone right now */ }
    }

    private void Forget()
    {
        foreach (Source source in _apps.Concat(_microphones)) source.Owner.Dispose();
        _apps.Clear();
        _microphones.Clear();
        _speakers?.Owner.Dispose();
        _speakers = null;
        _defaultMicrophone = null;
    }

    public void Dispose()
    {
        Forget();
        _enumerator.Dispose();
    }
}
