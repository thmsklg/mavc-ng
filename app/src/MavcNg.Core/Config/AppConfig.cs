using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using MavcNg.Core.Knobs;

namespace MavcNg.Core.Config;

/// <summary>One target as stored in the config file.</summary>
public sealed class TargetEntry
{
    public TargetKind Kind { get; set; } = TargetKind.None;

    public string Name { get; set; } = "";

    public KnobTarget ToKnobTarget() => Kind switch
    {
        TargetKind.Master => KnobTarget.Master,
        TargetKind.Application => KnobTarget.ForApplication(Name),
        TargetKind.Focused => KnobTarget.Focused,
        TargetKind.OtherApps => KnobTarget.OtherApps,
        _ => KnobTarget.None,
    };

    public static TargetEntry From(KnobTarget t) => new()
    {
        Kind = t.Kind,
        Name = t.Kind == TargetKind.Application ? t.Name : "",
    };
}

/// <summary>Settings for one physical knob. A knob can control several targets at once.</summary>
public sealed class KnobSettings
{
    /// <summary>All targets of this knob. This is the source of truth.</summary>
    public List<TargetEntry> Targets { get; set; } = new();

    /// <summary>Legacy single target, read once when loading old files, then moved into Targets.</summary>
    public TargetKind TargetKind { get; set; } = TargetKind.None;

    public string TargetName { get; set; } = "";

    public bool Reverse { get; set; }

    /// <summary>Measured physical range. Defaults to the full scale, which means "not calibrated".</summary>
    public int CalibrationMin { get; set; } = 0;

    public int CalibrationMax { get; set; } = 100;

    /// <summary>Dead zone at each end of travel, in percent (0..10).</summary>
    public int CalibrationDeadZone { get; set; } = 0;

    /// <summary>Response curve exponent (0.5..2, 1 = linear).</summary>
    public double CalibrationCurve { get; set; } = 1.0;

    [JsonIgnore]
    public Knobs.Calibration Calibration
    {
        get => new(CalibrationMin, CalibrationMax, CalibrationDeadZone, CalibrationCurve);
        set
        {
            var c = value.Clamped();
            CalibrationMin = c.Min;
            CalibrationMax = c.Max;
            CalibrationDeadZone = c.DeadZonePercent;
            CalibrationCurve = c.Curve;
        }
    }

    [JsonIgnore]
    public IReadOnlyList<KnobTarget> ResolvedTargets =>
        Targets.Select(t => t.ToKnobTarget()).Where(t => t.Kind != TargetKind.None).ToList();

    /// <summary>Replaces all targets. The legacy fields are cleared so they are not read again.</summary>
    public void SetTargets(IEnumerable<KnobTarget> targets)
    {
        Targets = targets.Where(t => t.Kind != TargetKind.None).Select(TargetEntry.From).ToList();
        TargetKind = TargetKind.None;
        TargetName = "";
    }

    /// <summary>Moves a legacy single target into the list, once.</summary>
    internal void MigrateLegacyTarget()
    {
        if (Targets.Count == 0 && TargetKind != TargetKind.None)
            Targets.Add(new TargetEntry { Kind = TargetKind, Name = TargetName });
        TargetKind = TargetKind.None;
        TargetName = "";
    }
}

/// <summary>The persisted application configuration.</summary>
public sealed class AppConfig
{
    public const int DefaultKnobCount = 5;

    public string SerialPort { get; set; } = "COM3";

    public int BaudRate { get; set; } = 115200;

    public List<KnobSettings> Knobs { get; set; } = CreateDefaultKnobs(DefaultKnobCount);

    /// <summary>Apps seen before. They stay in the target lists while closed, so their settings survive a restart.</summary>
    public List<string> KnownApps { get; set; } = new();

    /// <summary>Maps knob 1 to the last knob and so on, for hardware wired in the opposite direction.</summary>
    public bool ReverseKnobOrder { get; set; }

    /// <summary>Shows the knob level on screen for a moment after each change.</summary>
    public bool ShowOverlay { get; set; } = true;

    /// <summary>Overlay corner: "TopLeft", "TopRight", "BottomLeft" or "BottomRight".</summary>
    public string OverlayCorner { get; set; } = "BottomRight";

    /// <summary>
    /// What the overlay shows: "dial" (a potentiometer arc with the percentage in the middle),
    /// "ring" (an open ring, like a potentiometer's range), "bar", "percent" or "both" (percentage and bar).
    /// </summary>
    public string OverlayStyle { get; set; } = "dial";

    /// <summary>Overlay parts: the needle, the number and the dark background. Size: "small", "medium" or "large".</summary>
    public bool OverlayNeedle { get; set; } = false;

    public bool OverlayNumber { get; set; } = true;

    /// <summary>A white dot on the arc that marks the current position.</summary>
    public bool OverlayIndicator { get; set; } = true;

    /// <summary>Whether the overlay can be clicked (a click opens the main window). Off by default, so it never gets clicked by accident.</summary>
    public bool OverlayClickable { get; set; } = false;

    public bool OverlayBackground { get; set; } = true;

    public string OverlaySize { get; set; } = "small";

    /// <summary>Opacity of the overlay's dark background, 0.2 (almost clear) to 1 (solid).</summary>
    public double OverlayOpacity { get; set; } = 0.6;

    /// <summary>Seconds the overlay stays visible after the last change.</summary>
    public double OverlayHideSeconds { get; set; } = 1.5;

    /// <summary>Process names to hide from the target lists.</summary>
    public List<string> HiddenApps { get; set; } = new();

    /// <summary>Mode: "system", "dark" or "light". Follow Windows when "system".</summary>
    public string Theme { get; set; } = "system";

    /// <summary>Accent preset name: "green", "violet", "amber", "rose" or "blue".</summary>
    public string Accent { get; set; } = "green";

    public static List<KnobSettings> CreateDefaultKnobs(int count) =>
        Enumerable.Range(0, count).Select(_ => new KnobSettings()).ToList();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Parses JSON. Missing knobs are filled in so the list always has the expected length.</summary>
    public static AppConfig FromJson(string json)
    {
        var config = JsonSerializer.Deserialize<AppConfig>(json, Options) ?? new AppConfig();
        config.Knobs ??= new List<KnobSettings>();
        while (config.Knobs.Count < DefaultKnobCount)
            config.Knobs.Add(new KnobSettings());
        foreach (var knob in config.Knobs)
        {
            knob.Targets ??= new List<TargetEntry>();
            knob.MigrateLegacyTarget();
        }
        return config;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>
    /// Loads from disk. Returns defaults when the file is missing, and never throws for bad content,
    /// so a damaged config cannot stop the app from starting.
    /// A file that cannot be parsed is renamed to config.corrupt-&lt;time&gt;.json instead of being overwritten
    /// by the next save. The original MAVC lost user settings this way (issue #48).
    /// </summary>
    public static AppConfig Load(string path, out string? error)
    {
        error = null;
        if (!File.Exists(path))
            return new AppConfig();

        try
        {
            return FromJson(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Move(path, Path.Combine(Path.GetDirectoryName(path) ?? "", $"config.corrupt-{stamp}.json"));
            }
            catch (IOException)
            {
                // Could not move it aside; the file stays where it is.
            }
            return new AppConfig();
        }
    }

    /// <summary>Writes atomically: the content goes to a temp file that is then moved over the target.</summary>
    public void Save(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        string temp = path + ".tmp";
        File.WriteAllText(temp, ToJson());
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Default location: Documents\MAVC-NG\config.json.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MAVC-NG", "config.json");
}
