namespace MavcNg.Core.Knobs;

/// <summary>What a knob controls.</summary>
public enum TargetKind
{
    /// <summary>Nothing assigned.</summary>
    None,

    /// <summary>The master volume of the default playback device.</summary>
    Master,

    /// <summary>All audio sessions of a process, matched by process name (e.g. "discord").</summary>
    Application,

    /// <summary>The app in the foreground, whatever it is. Follows you while you switch windows.</summary>
    Focused,

    /// <summary>Every app that no other knob controls.</summary>
    OtherApps,

    /// <summary>The volume of the default recording device, such as a headset microphone.</summary>
    Microphone,
}

/// <summary>An assignment of a knob to an audio target.</summary>
public sealed record KnobTarget(TargetKind Kind, string Name = "")
{
    public static KnobTarget None { get; } = new(TargetKind.None);

    public static KnobTarget Master { get; } = new(TargetKind.Master);

    public static KnobTarget Focused { get; } = new(TargetKind.Focused);

    public static KnobTarget OtherApps { get; } = new(TargetKind.OtherApps);

    public static KnobTarget Microphone { get; } = new(TargetKind.Microphone);

    public static KnobTarget ForApplication(string processName) =>
        new(TargetKind.Application, processName);

    public override string ToString() => Kind switch
    {
        TargetKind.Master => "Master volume",
        TargetKind.Application => Name,
        TargetKind.Focused => "Focused app",
        TargetKind.OtherApps => "Other apps",
        TargetKind.Microphone => "Microphone",
        _ => "(unassigned)",
    };
}
