using System.Runtime.InteropServices;
using MavcNg.Core.Knobs;
using NAudio.CoreAudioApi;

namespace MavcNg.Audio;

/// <summary>
/// Applies knob volumes to Windows audio. Sessions are looked up on every call, so apps that start or stop
/// playing are picked up without a restart.
/// </summary>
public sealed class AudioMixer : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();

    /// <summary>
    /// Sets the volume of a target to a 0..1 level.
    /// <paramref name="claimed"/> lists the process names that have their own knob, so "Other apps" skips them.
    /// Returns how many endpoints or sessions were changed.
    /// </summary>
    public int Apply(KnobTarget target, float level, IReadOnlySet<string>? claimed = null)
    {
        level = Math.Clamp(level, 0f, 1f);
        switch (target.Kind)
        {
            case TargetKind.Master:
                using (var device = DefaultDevice())
                {
                    device.AudioEndpointVolume.MasterVolumeLevelScalar = level;
                    return 1;
                }

            case TargetKind.Application:
                return SetSessions(name => string.Equals(name, target.Name, StringComparison.OrdinalIgnoreCase), level);

            case TargetKind.Focused:
                string? focused = ForegroundProcessName();
                if (focused is null) return 0;
                return SetSessions(name => string.Equals(name, focused, StringComparison.OrdinalIgnoreCase), level);

            case TargetKind.OtherApps:
                var taken = claimed ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                return SetSessions(name => !taken.Contains(name), level);

            case TargetKind.Microphone when target.Name.Length == 0:
                try
                {
                    using var mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                    ApplyMicrophone(mic, level);
                    return 1;
                }
                catch (COMException)
                {
                    return 0; // no recording device
                }

            case TargetKind.Microphone:
                return ApplyMicrophones(name => string.Equals(name, target.Name, StringComparison.OrdinalIgnoreCase), level);

            case TargetKind.AllMicrophones:
                return ApplyMicrophones(_ => true, level);

            default:
                return 0;
        }
    }

    /// <summary>
    /// When true, a knob on the microphone is Windows 0..100 % in its lower half and adds gain above 100 % in its
    /// upper half (see MicrophoneCurve). When false, the whole knob is the Windows volume 0..100 %. Either way 0 mutes.
    /// </summary>
    public bool MicrophoneGain { get; set; } = true;

    private void ApplyMicrophone(MMDevice mic, float level)
    {
        var volume = mic.AudioEndpointVolume;
        if (!MicrophoneGain)
        {
            if (level <= 0.005f) { volume.Mute = true; return; }
            volume.MasterVolumeLevelScalar = level;
            if (volume.Mute) volume.Mute = false;
            return;
        }

        MicrophoneCurve.Setting s = MicrophoneCurve.Map(level);
        if (s.Mute) { volume.Mute = true; return; }
        volume.MasterVolumeLevelScalar = (float)s.WindowsVolume;
        if (volume.Mute) volume.Mute = false;
        // Above 100 %: Equalizer APO's preamp, when it processes this microphone.
        if (EqualizerApoGain.IsActiveOn(mic.ID))
            EqualizerApoGain.SetGain(mic.ID, s.GainDb);
    }

    /// <summary>Sets every plugged-in recording device whose name matches. Returns how many were changed.</summary>
    private int ApplyMicrophones(Func<string, bool> matches, float level)
    {
        int changed = 0;
        foreach (MMDevice mic in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            using (mic)
            {
                if (!matches(mic.FriendlyName)) continue;
                try { ApplyMicrophone(mic, level); changed++; }
                catch (COMException) { /* the device went away meanwhile */ }
            }
        }
        return changed;
    }

    /// <summary>The names of the recording devices that are plugged in right now.</summary>
    public IReadOnlyList<string> ListMicrophones()
    {
        var names = new List<string>();
        try
        {
            foreach (MMDevice mic in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                using (mic) names.Add(mic.FriendlyName);
        }
        catch (COMException)
        {
        }
        return names;
    }

    /// <summary>The default recording device: its name, and whether Equalizer APO can add gain on it.</summary>
    public (string Name, bool ApoInstalled, bool ApoOnMic)? MicrophoneInfo()
    {
        try
        {
            using var mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            return (mic.FriendlyName, EqualizerApoGain.ConfigFolder() is not null, EqualizerApoGain.IsActiveOn(mic.ID));
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>Lists the process names that currently have an audio session on the default device.</summary>
    public IReadOnlyList<string> ListApplications()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        using var device = DefaultDevice();
        var sessions = device.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
        {
            using var session = sessions[i];
            string? name = SessionName(session);
            if (!string.IsNullOrEmpty(name))
                names.Add(name);
        }
        return names.ToList();
    }

    /// <summary>
    /// The name Windows sounds use as a target. That session belongs to no process (its process ID is 0),
    /// so it gets this fixed name, the same idea as "Systemsounds" in the Windows volume mixer.
    /// </summary>
    public const string SystemSoundsName = "System sounds";

    /// <summary>The target name of a session: its process name, or "System sounds" for the Windows sounds.</summary>
    private static string? SessionName(AudioSessionControl session)
    {
        if (session.IsSystemSoundsSession) return SystemSoundsName;
        uint pid = session.GetProcessID;
        return pid == 0 ? null : ProcessName((int)pid);
    }

    /// <summary>The process name of the window the user is working in, or null when there is none.</summary>
    public static string? ForegroundProcessName()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == 0 ? null : ProcessName((int)pid);
    }

    private int SetSessions(Func<string, bool> matches, float level)
    {
        int changed = 0;
        using var device = DefaultDevice();
        var sessions = device.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
        {
            using var session = sessions[i];
            string? name = SessionName(session);
            if (name is null || !matches(name))
                continue;
            session.SimpleAudioVolume.Volume = level;
            changed++;
        }
        return changed;
    }

    private MMDevice DefaultDevice() =>
        _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

    private static string? ProcessName(int pid)
    {
        try
        {
            return System.Diagnostics.Process.GetProcessById(pid).ProcessName;
        }
        catch (ArgumentException)
        {
            return null; // process has already exited
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    public void Dispose() => _enumerator.Dispose();
}
