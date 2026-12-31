using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MavcNg.App.Services;

/// <summary>
/// The two helpers the knob box can need: Espressif's esptool to write the firmware, and the Silicon Labs
/// CP2102 USB driver. Neither ships with MAVC-NG. Each is downloaded once, from a fixed address, when it is
/// first needed, checked against a known SHA-256, and kept in %LOCALAPPDATA%\MAVC-NG\tools.
/// </summary>
public static class DeviceTools
{
    // esptool v5.4.0 for Windows, from Espressif's GitHub release. The zip holds esptool.exe, signed by Espressif.
    private const string EsptoolUrl = "https://github.com/espressif/esptool/releases/download/v5.4.0/esptool-v5.4.0-windows-amd64.zip";
    private const string EsptoolSha256 = "b7f6b9dd301a210b31f4829118c909c84aae23107f9ca1fdc14ccf4d7384be2e";
    private const string EsptoolVersion = "5.4.0";

    // Silicon Labs CP210x driver 11.4.0.393 (Windows 10 1809 and later, Windows 11), from the Microsoft Update
    // Catalog. Silicon Labs' own download page refuses programs, Windows Update does not. Signed by Microsoft (WHQL).
    private const string DriverUrl = "https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/drvs/2025/02/c88935e9-3a58-4d62-9f2e-1e57f76f0a18_daa26e176a8b975367075ea24f0dfeeda779ef4c.cab";
    private const string DriverSha256 = "9fd3f276f7af17e29d2ad29a1f28554c2103b3c944dfd87f6d37db45aa83cd0e";
    public const string DriverVersion = "11.4.0.393";

    /// <summary>The CP2102's USB vendor and product id, as Windows shows them in device ids.</summary>
    private const string Cp2102HardwareId = "VID_10C4&PID_EA60";

    private static readonly string ToolsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MAVC-NG", "tools");

    /// <summary>The firmware image that ships with the app, ready to write at address 0.</summary>
    public static string FirmwareImage => Path.Combine(AppContext.BaseDirectory, "Firmware", "mavc-ng-esp32.bin");

    /// <summary>The protocol version of that image. Null when the file is missing.</summary>
    public static int? FirmwareImageVersion => ImageVersion.Value;

    private static readonly Lazy<int?> ImageVersion = new(() =>
        File.Exists(FirmwareImage) ? MavcNg.Core.Protocol.FirmwareVersion.InImage(File.ReadAllBytes(FirmwareImage)) : null);

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    // ---------------------------------------------------------------- downloads

    /// <summary>Downloads url to file, reporting percent, and keeps it only when its SHA-256 matches.</summary>
    private static async Task DownloadVerifiedAsync(string url, string sha256, string file, IProgress<int>? percent, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string partial = file + ".part";
        using (var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            long? total = response.Content.Headers.ContentLength;
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var target = File.Create(partial);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (total > 0) percent?.Report((int)(done * 100 / total.Value));
            }
        }

        string actual;
        await using (var check = File.OpenRead(partial))
            actual = Convert.ToHexString(await SHA256.HashDataAsync(check, ct)).ToLowerInvariant();
        if (actual != sha256)
        {
            File.Delete(partial);
            throw new InvalidDataException("The download did not match the expected file, so it was not used. Try again later.");
        }
        File.Move(partial, file, overwrite: true);
    }

    // ---------------------------------------------------------------- esptool and flashing

    private static string EsptoolExe => Path.Combine(ToolsDir, $"esptool-{EsptoolVersion}", "esptool.exe");

    /// <summary>Returns esptool.exe, downloading it first when needed. status gets short progress texts.</summary>
    public static async Task<string> EnsureEsptoolAsync(IProgress<string> status, CancellationToken ct)
    {
        if (File.Exists(EsptoolExe)) return EsptoolExe;

        string zip = Path.Combine(ToolsDir, $"esptool-v{EsptoolVersion}-windows-amd64.zip");
        if (!File.Exists(zip))
        {
            status.Report("Downloading Espressif's esptool (about 65 MB, once)...");
            await DownloadVerifiedAsync(EsptoolUrl, EsptoolSha256, zip,
                new Progress<int>(p => status.Report($"Downloading Espressif's esptool (about 65 MB, once): {p}%")), ct);
        }

        status.Report("Unpacking esptool...");
        Directory.CreateDirectory(Path.GetDirectoryName(EsptoolExe)!);
        using (ZipArchive archive = ZipFile.OpenRead(zip))
        {
            foreach (string name in new[] { "esptool.exe", "LICENSE" })
            {
                ZipArchiveEntry entry = archive.Entries.First(e => e.Name == name);
                entry.ExtractToFile(Path.Combine(Path.GetDirectoryName(EsptoolExe)!, name), overwrite: true);
            }
        }
        File.Delete(zip);   // only esptool.exe is needed; the zip is large
        return EsptoolExe;
    }

    /// <summary>
    /// Writes the bundled firmware to the board on port. The port must be free (close the app's own connection first).
    /// progress gets the percent written; lines gets esptool's messages. Returns esptool's last message on failure.
    /// </summary>
    public static async Task FlashAsync(string port, IProgress<string> status, IProgress<int> percent, CancellationToken ct)
    {
        if (!File.Exists(FirmwareImage))
            throw new FileNotFoundException("The firmware image is missing from this copy of MAVC-NG.", FirmwareImage);

        string esptool = await EnsureEsptoolAsync(status, ct);
        status.Report($"Writing the firmware to the knob box on {port}. Do not unplug it.");

        var start = new ProcessStartInfo(esptool)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string arg in new[] { "--chip", "esp32", "--port", port, "--baud", "460800", "write-flash", "0x0", FirmwareImage })
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start) ?? throw new InvalidOperationException("esptool did not start.");
        string last = "";
        var errors = new StringBuilder();
        var stderr = Task.Run(async () =>
        {
            string? line;
            while ((line = await process.StandardError.ReadLineAsync(ct)) is not null) errors.AppendLine(line);
        }, ct);

        // esptool redraws its progress line with carriage returns, so read characters, not lines.
        var current = new StringBuilder();
        var buffer = new char[256];
        int read;
        while ((read = await process.StandardOutput.ReadAsync(buffer, ct)) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                char c = buffer[i];
                if (c is '\r' or '\n')
                {
                    if (current.Length > 0) last = Report(current.ToString(), status, percent) ?? last;
                    current.Clear();
                }
                else current.Append(c);
            }
        }
        if (current.Length > 0) last = Report(current.ToString(), status, percent) ?? last;

        await process.WaitForExitAsync(ct);
        await stderr;
        if (process.ExitCode != 0)
        {
            string reason = errors.ToString().Trim();
            if (reason.Length == 0) reason = last;
            throw new InvalidOperationException(FriendlyFlashError(reason));
        }
        percent.Report(100);
    }

    private static readonly Regex Percent = new(@"(\d{1,3}(?:\.\d)?)\s?%", RegexOptions.Compiled);

    /// <summary>Turns one esptool line into progress. Returns the line when it is worth keeping as the last message.</summary>
    private static string? Report(string line, IProgress<string> status, IProgress<int> percent)
    {
        line = line.Trim();
        if (line.Length == 0) return null;
        Match m = Percent.Match(line);
        if (line.Contains("Writing", StringComparison.OrdinalIgnoreCase) && m.Success
            && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double p))
        {
            percent.Report((int)Math.Clamp(p, 0, 100));
            return null;
        }
        if (line.StartsWith("Connecting", StringComparison.OrdinalIgnoreCase)) status.Report("Connecting to the knob box...");
        else if (line.StartsWith("Erasing", StringComparison.OrdinalIgnoreCase)) status.Report("Erasing the old firmware...");
        else if (line.StartsWith("Hash of data verified", StringComparison.OrdinalIgnoreCase)) status.Report("Written and verified. Restarting the knob box...");
        return line;
    }

    private static string FriendlyFlashError(string esptoolMessage)
    {
        if (esptoolMessage.Contains("Failed to connect", StringComparison.OrdinalIgnoreCase)
            || esptoolMessage.Contains("No serial data received", StringComparison.OrdinalIgnoreCase))
            return "The knob box did not answer. Hold its BOOT button, press Flash again, and let go once writing starts.";
        if (esptoolMessage.Contains("could not open port", StringComparison.OrdinalIgnoreCase)
            || esptoolMessage.Contains("PermissionError", StringComparison.OrdinalIgnoreCase))
            return "The port is in use by another program. Close it (for example a serial monitor) and try again.";
        string lastLine = esptoolMessage.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "";
        return $"Flashing failed: {lastLine}";
    }

    // ---------------------------------------------------------------- CP2102 driver

    /// <summary>True when Windows has a Silicon Labs CP210x driver in its driver store.</summary>
    public static bool IsDriverInstalled() => InstalledDriverVersion() is not null;

    /// <summary>The newest Silicon Labs CP210x driver version in the driver store, or null when there is none.</summary>
    public static string? InstalledDriverVersion()
    {
        try
        {
            string store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "DriverStore", "FileRepository");
            Version? best = null;
            // Current packages name their file silabser.inf; older ones (6.x) slabvcp.inf.
            foreach (string name in new[] { "silabser.inf", "slabvcp.inf" })
                foreach (string dir in Directory.EnumerateDirectories(store, name + "_*"))
                {
                    string inf = Path.Combine(dir, name);
                    if (!File.Exists(inf)) continue;
                    Match m = Regex.Match(File.ReadAllText(inf), @"DriverVer\s*=\s*[^,]*,\s*([\d.]+)");
                    if (m.Success && Version.TryParse(m.Groups[1].Value, out Version? v) && (best is null || v > best)) best = v;
                }
            return best?.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>True when a CP2102 is plugged in right now, whether or not its driver is installed.</summary>
    public static bool IsCp2102Present()
    {
        try
        {
            using var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\" + Cp2102HardwareId);
            if (usb is null) return false;
            foreach (string instance in usb.GetSubKeyNames())
            {
                // Windows keeps entries for devices that were plugged in before; "Control" exists only while one is present.
                using var control = usb.OpenSubKey(instance + @"\Control");
                if (control is not null) return true;
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
        }
        return false;
    }

    /// <summary>
    /// Downloads the CP2102 driver and installs it. Installing a driver needs administrator rights, so Windows asks
    /// for permission. Returns false when the user said no.
    /// </summary>
    public static async Task<bool> InstallDriverAsync(IProgress<string> status, CancellationToken ct)
    {
        string folder = Path.Combine(ToolsDir, $"cp210x-{DriverVersion}");
        string inf = Path.Combine(folder, "silabser.inf");
        if (!File.Exists(inf))
        {
            string cab = Path.Combine(ToolsDir, $"cp210x-{DriverVersion}.cab");
            status.Report("Downloading the CP2102 driver from Windows Update...");
            await DownloadVerifiedAsync(DriverUrl, DriverSha256, cab, null, ct);

            status.Report("Unpacking the driver...");
            Directory.CreateDirectory(folder);
            string expand = Path.Combine(Environment.SystemDirectory, "expand.exe");
            await RunHiddenAsync(expand, ct, cab, "-F:*", folder);
            File.Delete(cab);
            if (!File.Exists(inf)) throw new InvalidDataException("The driver package was not complete.");
        }

        status.Report("Installing the driver. Windows asks for permission...");
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"))
        {
            UseShellExecute = true,          // needed for the administrator prompt
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments = $"/add-driver \"{inf}\" /install",
        };
        Process? process;
        try
        {
            process = Process.Start(start);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)   // the user chose No in the permission prompt
        {
            return false;
        }
        if (process is null) throw new InvalidOperationException("The driver installer did not start.");
        using (process)
        {
            await process.WaitForExitAsync(ct);
            // 0: installed. 3010: installed, restart needed. 259: already installed and up to date.
            if (process.ExitCode is not (0 or 3010 or 259))
                throw new InvalidOperationException($"Windows could not install the driver (code {process.ExitCode}).");
        }
        return true;
    }

    private static async Task RunHiddenAsync(string exe, CancellationToken ct, params string[] args)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string a in args) start.ArgumentList.Add(a);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{Path.GetFileName(exe)} did not start.");
        await process.WaitForExitAsync(ct);
        if (process.ExitCode != 0) throw new InvalidOperationException($"{Path.GetFileName(exe)} failed (code {process.ExitCode}).");
    }
}
