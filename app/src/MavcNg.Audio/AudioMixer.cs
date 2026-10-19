using MavcNg.Core.Knobs;
using NAudio.CoreAudioApi;

namespace MavcNg.Audio;

/// <summary>
/// Applies knob volumes to Windows audio. Sessions are resolved on every call,
/// so apps that start or stop playing are picked up without a restart.
/// </summary>
public sealed class AudioMixer : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();

    /// <summary>Sets a target to a 0..1 level. Returns how many endpoints or sessions were changed.</summary>
    public int Apply(KnobTarget target, float level)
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
                return SetApplicationVolume(target.Name, level);

            default:
                return 0;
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
            if (session.GetProcessID == 0)
                continue;
            string? name = ProcessName((int)session.GetProcessID);
            if (!string.IsNullOrEmpty(name))
                names.Add(name);
        }
        return names.ToList();
    }

    private int SetApplicationVolume(string processName, float level)
    {
        int changed = 0;
        using var device = DefaultDevice();
        var sessions = device.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
        {
            using var session = sessions[i];
            if (session.GetProcessID == 0)
                continue;
            if (!string.Equals(ProcessName((int)session.GetProcessID), processName, StringComparison.OrdinalIgnoreCase))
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

    public void Dispose() => _enumerator.Dispose();
}
