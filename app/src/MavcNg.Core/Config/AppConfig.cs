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
        TargetKind.Microphone => Name.Length == 0 ? KnobTarget.Microphone : KnobTarget.ForMicrophone(Name),
        TargetKind.AllMicrophones => KnobTarget.AllMicrophones,
        _ => KnobTarget.None,
    };

    public static TargetEntry From(KnobTarget t) => new()
    {
        Kind = t.Kind,
        Name = t.Kind is TargetKind.Application or TargetKind.Microphone ? t.Name : "",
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

    /// <summary>
    /// False: the knob box is ignored for this knob, so only the on-screen slider and presets change it. For a knob with
    /// no potentiometer behind it, or one that acts up.
    /// </summary>
    public bool UseHardware { get; set; } = true;

    /// <summary>
    /// The level (0..100) of a knob that does not follow the knob box, so it has no potentiometer to start from.
    /// Missing means 100: a knob such as the microphone starts at full volume. It is applied at start,
    /// and "Keep it at this level" then keeps it there.
    /// </summary>
    public int? Level { get; set; }

    /// <summary>
    /// Keep this knob's targets at its level: every 2 seconds they are read, and one a program has changed is set back.
    /// For a microphone that apps keep turning down. Off unless switched on for the knob.
    /// </summary>
    public bool HoldLevel { get; set; }

    /// <summary>
    /// Whether this knob appears on the overlay. On by default; older config files do not have it and so keep every knob
    /// shown. Switch it off for a knob that has no real knob, such as the microphone.
    /// </summary>
    public bool ShowInOverlay { get; set; } = true;

    /// <summary>The name the user gave this knob, or empty for "Knob 1" and so on.</summary>
    public string Name { get; set; } = "";

    /// <summary>Measured physical range in raw ADC readings. Defaults to the full scale, which means "not calibrated".</summary>
    public int CalibrationRawMin { get; set; } = KnobMath.RawMin;

    public int CalibrationRawMax { get; set; } = KnobMath.RawMax;

    /// <summary>Legacy range and middle in percent, read once when loading old files, then moved into the raw ones.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CalibrationMin { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CalibrationMax { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CalibrationMid { get; set; }

    /// <summary>Dead zone at the start of travel, in percent (0..10). Also the end's, unless CalibrationDeadZoneEnd is set.</summary>
    public int CalibrationDeadZone { get; set; } = 0;

    /// <summary>Dead zone at the end of travel, in percent (0..10). Missing means the same as the start.</summary>
    public int? CalibrationDeadZoneEnd { get; set; }

    /// <summary>Response curve exponent (0.5..2, 1 = linear).</summary>
    public double CalibrationCurve { get; set; } = 1.0;

    /// <summary>The calibration is kept but switched off: readings are used as they come.</summary>
    public bool CalibrationOff { get; set; }

    /// <summary>The knob's range was measured with a sweep.</summary>
    public bool CalibrationMeasured { get; set; }

    /// <summary>The raw reading at the position that looks like the middle on the box; it gives 50%. Missing means not set.</summary>
    public int? CalibrationRawMid { get; set; }

    [JsonIgnore]
    public Knobs.Calibration Calibration
    {
        get => new(CalibrationRawMin, CalibrationRawMax, CalibrationDeadZone, CalibrationCurve, CalibrationDeadZoneEnd, CalibrationOff, CalibrationMeasured, CalibrationRawMid);
        set
        {
            var c = value.Clamped();
            CalibrationRawMin = c.Min;
            CalibrationRawMax = c.Max;
            CalibrationDeadZone = c.DeadZonePercent;
            CalibrationDeadZoneEnd = c.DeadZoneEndPercent;
            CalibrationCurve = c.Curve;
            CalibrationOff = c.Off;
            CalibrationMeasured = c.Measured;
            CalibrationRawMid = c.Mid;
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

    /// <summary>Converts a calibration saved in percent to raw readings, once.</summary>
    internal void MigratePercentCalibration()
    {
        if (CalibrationMin is int min) CalibrationRawMin = KnobMath.FromPercent(min);
        if (CalibrationMax is int max) CalibrationRawMax = KnobMath.FromPercent(max);
        if (CalibrationMid is int mid) CalibrationRawMid = KnobMath.FromPercent(mid);
        CalibrationMin = CalibrationMax = CalibrationMid = null;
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

    /// <summary>The protocol has knob letters A to P.</summary>
    public const int MaxKnobCount = 16;

    /// <summary>How many knobs the box has. The cards, calibration and settings follow this number.</summary>
    public int KnobCount { get; set; } = DefaultKnobCount;

    public string SerialPort { get; set; } = "COM3";

    public int BaudRate { get; set; } = 115200;

    public List<KnobSettings> Knobs { get; set; } = CreateDefaultKnobs(DefaultKnobCount);

    /// <summary>Apps seen before. They stay in the target lists while closed, so their settings survive a restart.</summary>
    public List<string> KnownApps { get; set; } = new();

    /// <summary>The names of games whose program is called something else, by program name (see AppNames).</summary>
    public Dictionary<string, string> AppNames { get; set; } = new();

    /// <summary>Maps knob 1 to the last knob and so on, for hardware wired in the opposite direction.</summary>
    public bool ReverseKnobOrder { get; set; }

    /// <summary>Shows the knob level on screen for a moment after each change.</summary>
    public bool ShowOverlay { get; set; } = true;

    /// <summary>Whether MAVC-NG looks for a newer release on GitHub when it starts. Nothing is installed without a click.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Whether previews are offered as updates too, not only stable releases.</summary>
    public bool PreviewUpdates { get; set; }

    /// <summary>The newest firmware version the user chose not to flash. MAVC-NG reminds them again when it ships a newer one.</summary>
    public int SkippedFirmware { get; set; }

    /// <summary>Legacy overlay corner: "TopLeft", "TopRight", "BottomLeft" or "BottomRight". Read once into OverlayX and OverlayY.</summary>
    public string OverlayCorner { get; set; } = "BottomRight";

    /// <summary>
    /// Overlay position across the screen, 0 (left edge) to 100 (right edge). The overlay always stays on screen.
    /// Missing in older files: then it comes from OverlayCorner.
    /// </summary>
    public double? OverlayX { get; set; }

    /// <summary>Overlay position down the screen, 0 (top) to 100 (bottom, just above the taskbar).</summary>
    public double? OverlayY { get; set; }

    /// <summary>The X and Y (0..100) that put the overlay in a named corner.</summary>
    public static (double X, double Y) CornerPosition(string corner) => (
        corner.Contains("Left", StringComparison.OrdinalIgnoreCase) ? 0 : 100,
        corner.StartsWith("Top", StringComparison.OrdinalIgnoreCase) ? 0 : 100);

    /// <summary>
    /// What the overlay looks like: "dial" (a potentiometer arc), "ring" (a slimmer arc), "bar", or "both" (a large
    /// number over a bar). Every style shows the level, the percentage and the knob. The old "percent" is read as "both".
    /// </summary>
    public string OverlayStyle { get; set; } = "dial";

    /// <summary>Overlay parts: the needle, the number and the dark background.</summary>
    public bool OverlayNeedle { get; set; } = false;

    /// <summary>Shows the percentage on the overlay.</summary>
    public bool OverlayNumber { get; set; } = true;

    /// <summary>Shows which knob moved ("Knob 2") on the overlay.</summary>
    public bool OverlayName { get; set; } = true;

    /// <summary>Shows every knob on the overlay at once, with the one that moved highlighted.</summary>
    public bool OverlayShowAll { get; set; } = false;

    /// <summary>A white dot on the arc that marks the current position.</summary>
    public bool OverlayIndicator { get; set; } = true;

    /// <summary>Whether the overlay's level moves with the sound of the knob's targets.</summary>
    public bool OverlaySound { get; set; } = true;

    /// <summary>Whether the overlay can be clicked (a click opens the main window). Off by default, so it never gets clicked by accident.</summary>
    public bool OverlayClickable { get; set; } = false;

    public bool OverlayBackground { get; set; } = true;

    /// <summary>Whether the knob number is drawn (in the dial, and before a name). Missing in older files: then it follows OverlayName, as before.</summary>
    public bool? OverlayIndex { get; set; }

    /// <summary>Overlay text colour as #RRGGBB.</summary>
    public string OverlayTextColor { get; set; } = "#FFFFFF";

    /// <summary>Colour of the overlay's background card as #RRGGBB (see OverlayBackground and OverlayOpacity).</summary>
    public string OverlayBackgroundColor { get; set; } = "#202020";

    /// <summary>Colour of the level arc or bar as #RRGGBB; empty follows the accent colour.</summary>
    public string OverlayBarColor { get; set; } = "";

    /// <summary>The halo behind the overlay: "text" (text only), "all" (text and shapes) or "off".</summary>
    public string OverlayHalo { get; set; } = "text";

    /// <summary>Blur size of the halo in pixels.</summary>
    public int OverlayHaloSize { get; set; } = 6;

    /// <summary>Halo colour as #RRGGBB.</summary>
    public string OverlayHaloColor { get; set; } = "#000000";


    /// <summary>Overlay size in percent. Scales the whole overlay: dial, number, bar and text together.</summary>
    public int OverlayScale { get; set; } = 60;

    /// <summary>The size of the whole window's contents, in percent (75..150). 100 is the normal size.</summary>
    public int UiScale { get; set; } = 100;

    /// <summary>The logo of the window, the taskbar and the tray: "knob" or "legacy" (the MAVC letters on the enclosure).</summary>
    public string Logo { get; set; } = "knob";

    /// <summary>How the connection is shown in the sidebar: "plug" (animated when it changes) or "dot".</summary>
    public string ConnectionIndicator { get; set; } = "dot";

    /// <summary>Whether each knob's slider moves with the sound of its targets.</summary>
    public bool ShowSoundLevels { get; set; } = true;

    /// <summary>For slow PCs: no live sound levels, whatever their own settings say, and apps are looked for less often.</summary>
    public bool LessPower { get; set; }

    /// <summary>Opacity of the overlay's dark background, 0.2 (almost clear) to 1 (solid).</summary>
    public double OverlayOpacity { get; set; } = 0.75;

    /// <summary>Seconds the overlay stays visible after the last change.</summary>
    public double OverlayHideSeconds { get; set; } = 1.5;

    /// <summary>How the knob cards are laid out: "columns" (side by side) or "rows" (stacked).</summary>
    public string CardLayout { get; set; } = "columns";

    /// <summary>The sidebar shows the names next to its icons.</summary>
    public bool SidebarExpanded { get; set; }

    /// <summary>Where the window was last, and how big (device-independent pixels). Empty until the window has been placed once.</summary>
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }

    /// <summary>The window was maximised; the size above is the size it returns to.</summary>
    public bool WindowMaximized { get; set; }

    /// <summary>Process names to hide from the target lists.</summary>
    public List<string> HiddenApps { get; set; } = new();

    /// <summary>Version of the built-in blacklist that has been added. Bumped when the defaults change, so each change is added once.</summary>
    public int SystemAppsVersion { get; set; }

    /// <summary>Volume presets, each with its own hotkey.</summary>
    public List<PresetConfig> Presets { get; set; } = new();

    /// <summary>Mode: "system", "dark" or "light". Follow Windows when "system".</summary>
    public string Theme { get; set; } = "system";

    /// <summary>Accent preset name: "green", "violet", "amber", "rose" or "blue".</summary>
    public string Accent { get; set; } = "green";

    /// <summary>The colour (#RRGGBB) used when the accent is "custom". Older files do not have it.</summary>
    public string AccentCustom { get; set; } = "#E8590C";

    /// <summary>Name of the style: how the parts look, apart from the colours. Empty: the default. Older files do not have it.</summary>
    public string Style { get; set; } = "";

    /// <summary>The parts of the style the user changed, such as "corners": "round". Empty: the style as it is.</summary>
    public Dictionary<string, string> StyleParts { get; set; } = new();

    /// <summary>The font of all text. Empty means the default, Segoe UI Variable. Older files do not have it.</summary>
    public string FontFamily { get; set; } = "";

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
        config.StyleParts ??= new Dictionary<string, string>();
        config.KnobCount = Math.Clamp(config.KnobCount, 1, MaxKnobCount);
        while (config.Knobs.Count < config.KnobCount)
            config.Knobs.Add(new KnobSettings());
        if (config.Knobs.Count > config.KnobCount)
            config.Knobs.RemoveRange(config.KnobCount, config.Knobs.Count - config.KnobCount);
        foreach (var knob in config.Knobs)
        {
            knob.Targets ??= new List<TargetEntry>();
            knob.MigrateLegacyTarget();
            knob.MigratePercentCalibration();
        }
        var (x, y) = CornerPosition(config.OverlayCorner ?? "BottomRight");
        config.OverlayX = Math.Clamp(config.OverlayX ?? x, 0, 100);
        config.OverlayY = Math.Clamp(config.OverlayY ?? y, 0, 100);
        if (config.OverlayStyle == "percent") config.OverlayStyle = "both";   // every style now has its bar or dial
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
