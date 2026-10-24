using System.Globalization;
using Microsoft.Win32;

namespace MavcNg.Audio;

/// <summary>
/// Gain above Windows' 100 % for a microphone, through Equalizer APO's preamp. Windows cannot make a microphone
/// louder than its driver's maximum; Equalizer APO processes the signal and can. MAVC-NG writes its own file,
/// mavc-ng-mic.txt, and once adds a block to config.txt that includes that file for this one microphone only.
/// Equalizer APO reloads its config when a file changes.
/// </summary>
public static class EqualizerApoGain
{
    /// <summary>Equalizer APO's own id, which Windows lists in the effects of every device it processes.</summary>
    private const string ApoClsid = "EACD2258-FCAC-4FF4-B36D-419E924A6D79";

    private const string Marker = "# MAVC-NG microphone gain";

    /// <summary>The last gain written per device, so an unchanged value is not written again.</summary>
    private static readonly Dictionary<string, double> LastWritten = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Each microphone has its own gain file, so two knobs on two microphones never overwrite each other.</summary>
    public static string GainFile(string endpointId) =>
        $"mavc-ng-mic-{DeviceGuid(endpointId).Trim('{', '}')[..8]}.txt";

    /// <summary>Equalizer APO's config folder, or null when it is not installed.</summary>
    public static string? ConfigFolder()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO");
            return key?.GetValue("ConfigPath") is string path && Directory.Exists(path) ? path : null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>The device GUID from a Windows endpoint id such as "{0.0.1.00000000}.{02163f84-...}".</summary>
    public static string DeviceGuid(string endpointId)
    {
        int dot = endpointId.LastIndexOf('.');
        return dot >= 0 ? endpointId[(dot + 1)..] : endpointId;
    }

    private static (string Id, bool Active, DateTime At) _activeCache;

    /// <summary>True when Equalizer APO processes this recording device. Checked at most every few seconds.</summary>
    public static bool IsActiveOn(string endpointId)
    {
        var cached = _activeCache;
        if (cached.Id == endpointId && DateTime.UtcNow - cached.At < TimeSpan.FromSeconds(5)) return cached.Active;
        bool active = ReadActive(endpointId);
        _activeCache = (endpointId, active, DateTime.UtcNow);
        return active;
    }

    private static bool ReadActive(string endpointId)
    {
        try
        {
            using var fx = Registry.LocalMachine.OpenSubKey(
                $@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture\{DeviceGuid(endpointId)}\FxProperties");
            if (fx is null) return false;
            return fx.GetValueNames().Any(name =>
                fx.GetValue(name) is string value && value.Contains(ApoClsid, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>The lines MAVC-NG adds to config.txt: its gain file, for this one device only.</summary>
    public static string ConfigBlock(string endpointId) =>
        $"\r\n{Marker}: written by MAVC-NG, which sets {GainFile(endpointId)}. Remove these lines to stop it.\r\n" +
        $"Device: {DeviceGuid(endpointId)}\r\nInclude: {GainFile(endpointId)}\r\nDevice: all\r\n";

    /// <summary>The gain file's content for a gain in dB.</summary>
    public static string GainText(double db) =>
        $"# Set by MAVC-NG from the microphone knob.\r\nPreamp: {db.ToString("0.0", CultureInfo.InvariantCulture)} dB\r\n";

    /// <summary>
    /// Sets the microphone's extra gain. Writes only when the value changes by 0.1 dB or more, so a turning
    /// knob does not rewrite the file for every reading.
    /// </summary>
    public static void SetGain(string endpointId, double db)
    {
        string? folder = ConfigFolder();
        if (folder is null) return;
        db = Math.Round(db, 1);
        lock (LastWritten)
        {
            if (LastWritten.TryGetValue(endpointId, out double last) && Math.Abs(db - last) < 0.05) return;
            LastWritten[endpointId] = db;
        }

        string config = Path.Combine(folder, "config.txt");
        string text = File.Exists(config) ? File.ReadAllText(config) : "";
        string block = ConfigBlock(endpointId);
        if (!text.Contains(block.Trim(), StringComparison.Ordinal))
            File.AppendAllText(config, block);

        File.WriteAllText(Path.Combine(folder, GainFile(endpointId)), GainText(db));
    }
}
