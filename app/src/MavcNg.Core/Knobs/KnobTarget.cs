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
}

/// <summary>An assignment of a knob to an audio target.</summary>
public sealed record KnobTarget(TargetKind Kind, string Name = "")
{
    public static KnobTarget None { get; } = new(TargetKind.None);

    public static KnobTarget Master { get; } = new(TargetKind.Master);

    public static KnobTarget ForApplication(string processName) =>
        new(TargetKind.Application, processName);

    public override string ToString() => Kind switch
    {
        TargetKind.Master => "Master volume",
        TargetKind.Application => Name,
        _ => "(unassigned)",
    };
}
