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
    /// <paramref name="keep"/> makes a microphone stay at that level: a program that changes its volume is undone at once.
    /// Muting it by hand (for example a mute key) is not undone; only a knob at 0 mutes. <paramref name="leaveMute"/> is for
    /// putting a volume back: it then leaves a muted microphone muted.
    /// </summary>
    public int Apply(KnobTarget target, float level, IReadOnlySet<string>? claimed = null, bool keep = false, bool leaveMute = false)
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
                    ApplyMicrophone(mic, level, keep, leaveMute);
                    return 1;
                }
                catch (COMException)
                {
                    return 0; // no recording device
                }

            case TargetKind.Microphone:
                return ApplyMicrophones(name => string.Equals(name, target.Name, StringComparison.OrdinalIgnoreCase), level, keep, leaveMute);

            case TargetKind.AllMicrophones:
                return ApplyMicrophones(_ => true, level, keep, leaveMute);

            default:
                return 0;
        }
    }

    /// <summary>A microphone a knob has set, kept open so Windows reports every change to it.</summary>
    private sealed class HeldMicrophone(MMDevice device) : IDisposable
    {
        public MMDevice Device { get; } = device;
        public float Level { get; set; }
        public bool Mute { get; set; }

        /// <summary>The knob is switched to "Keep it at this level": a change by another program is undone.</summary>
        public bool Keep { get; set; }

        public void Dispose() => Device.Dispose();
    }

    private readonly Dictionary<string, HeldMicrophone> _held = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _heldGate = new();

    /// <summary>The knob's level is the Windows volume, 0..100 %. At 0 the microphone is muted.</summary>
    private void ApplyMicrophone(MMDevice mic, float level, bool keep, bool leaveMute)
    {
        bool mute = level <= 0.005f;
        SetMicrophone(mic.AudioEndpointVolume, level, mute, leaveMute);
        Hold(mic.ID, level, mute, keep);
    }

    private static void SetMicrophone(AudioEndpointVolume volume, float level, bool mute, bool leaveMute = false)
    {
        if (mute)
        {
            if (!volume.Mute) volume.Mute = true;
            return;
        }
        if (Math.Abs(volume.MasterVolumeLevelScalar - level) > 0.004f) volume.MasterVolumeLevelScalar = level;
        if (volume.Mute && !leaveMute) volume.Mute = false;
    }

    /// <summary>Remembers what the knob set, and starts listening to the microphone the first time a knob keeps it.</summary>
    private void Hold(string deviceId, float level, bool mute, bool keep)
    {
        lock (_heldGate)
        {
            if (!_held.TryGetValue(deviceId, out HeldMicrophone? held))
            {
                if (!keep) return;
                MMDevice device;
                try { device = _enumerator.GetDevice(deviceId); }
                catch (COMException) { return; }
                held = new HeldMicrophone(device);
                HeldMicrophone listening = held;
                device.AudioEndpointVolume.OnVolumeNotification += data => OnMicrophoneChanged(listening, data);
                _held[deviceId] = held;
            }
            held.Level = level;
            held.Mute = mute;
            held.Keep = keep;
        }
    }

    /// <summary>
    /// Stops listening to the held microphones, so the next change a knob makes listens afresh. Windows' change
    /// reports can stop for good (the microphone was plugged in again, the PC slept); after a fresh start they come again.
    /// </summary>
    public void ListenAgain()
    {
        lock (_heldGate)
        {
            foreach (HeldMicrophone held in _held.Values) held.Dispose();
            _held.Clear();
        }
    }

    /// <summary>
    /// Stops holding every microphone that is not in <paramref name="deviceIds"/>. A microphone held earlier (for example
    /// the default one before another became the default) must not stay held for good.
    /// </summary>
    public void KeepOnly(IReadOnlySet<string> deviceIds)
    {
        lock (_heldGate)
        {
            foreach (string id in _held.Keys.Where(id => !deviceIds.Contains(id)).ToList())
            {
                _held[id].Dispose();
                _held.Remove(id);
            }
        }
    }

    /// <summary>The device IDs of the plugged-in microphones a microphone target means right now.</summary>
    public IReadOnlyList<string> MicrophoneIds(KnobTarget target)
    {
        var ids = new List<string>();
        try
        {
            if (target.Kind == TargetKind.Microphone && target.Name.Length == 0)
            {
                using var mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                ids.Add(mic.ID);
            }
            else if (target.Kind is TargetKind.Microphone or TargetKind.AllMicrophones)
            {
                foreach (MMDevice mic in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                    using (mic)
                        if (target.Kind == TargetKind.AllMicrophones || string.Equals(mic.FriendlyName, target.Name, StringComparison.OrdinalIgnoreCase))
                            ids.Add(mic.ID);
            }
        }
        catch (COMException) { /* no recording device */ }
        return ids;
    }

    /// <summary>Windows reports a change to a held microphone. Anything that is not the knob's value is undone.</summary>
    private void OnMicrophoneChanged(HeldMicrophone held, AudioVolumeNotificationData data)
    {
        float level;
        bool mute;
        lock (_heldGate)
        {
            if (!held.Keep) return;
            level = held.Level;
            mute = held.Mute;
        }
        // Only the volume is kept (and the mute of a knob at 0). Someone muting the microphone by hand stays muted.
        bool moved = mute ? !data.Muted : Math.Abs(data.MasterVolume - level) > 0.01f;
        if (!moved) return;

        // Not from inside Windows' notification: put it back from a worker thread.
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { SetMicrophone(held.Device.AudioEndpointVolume, level, mute, leaveMute: true); }
            catch (COMException) { /* unplugged meanwhile */ }
        });
    }

    /// <summary>Sets every plugged-in recording device whose name matches. Returns how many were changed.</summary>
    private int ApplyMicrophones(Func<string, bool> matches, float level, bool keep, bool leaveMute)
    {
        int changed = 0;
        foreach (MMDevice mic in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            using (mic)
            {
                if (!matches(mic.FriendlyName)) continue;
                try { ApplyMicrophone(mic, level, keep, leaveMute); changed++; }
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

    /// <summary>
    /// The current volume of a target (0..1), or null when it has none to read: an app that is not playing, or a
    /// function such as Focused app. A muted microphone reads as 0. Used to put a target back after a preset.
    /// </summary>
    public float? ReadVolume(KnobTarget target, bool muteCounts = true)
    {
        try
        {
            switch (target.Kind)
            {
                case TargetKind.Master:
                    using (var device = DefaultDevice()) return device.AudioEndpointVolume.MasterVolumeLevelScalar;
                case TargetKind.Application:
                    using (var device = DefaultDevice())
                    {
                        var sessions = device.AudioSessionManager.Sessions;
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            using var session = sessions[i];
                            if (string.Equals(SessionName(session), target.Name, StringComparison.OrdinalIgnoreCase))
                                return session.SimpleAudioVolume.Volume;
                        }
                        return null;
                    }
                case TargetKind.Microphone when target.Name.Length == 0:
                    using (var mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications))
                        return muteCounts && mic.AudioEndpointVolume.Mute ? 0 : mic.AudioEndpointVolume.MasterVolumeLevelScalar;
                case TargetKind.Microphone:
                    foreach (MMDevice mic in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                        using (mic)
                            if (string.Equals(mic.FriendlyName, target.Name, StringComparison.OrdinalIgnoreCase))
                                return muteCounts && mic.AudioEndpointVolume.Mute ? 0 : mic.AudioEndpointVolume.MasterVolumeLevelScalar;
                    return null;
                default:
                    return null;
            }
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>The name of the default recording device, or null when there is none.</summary>
    public string? DefaultMicrophoneName()
    {
        try
        {
            using var mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            return mic.FriendlyName;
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

    public void Dispose()
    {
        lock (_heldGate)
        {
            foreach (HeldMicrophone held in _held.Values) held.Dispose();
            _held.Clear();
        }
        _enumerator.Dispose();
    }
}
