using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;

namespace MavcNg.App.Services;

/// <summary>
/// Downloads a release, checks it, and swaps it in. The running program cannot replace its own files, so a small
/// PowerShell script waits for it to exit, copies the new files over the old ones and starts the new version.
/// Nothing is run from the download itself: it is only unpacked and copied, after its SHA-256 matched the one the
/// release publishes and its program file turned out to be a newer version.
/// </summary>
public static class UpdateInstaller
{
    private static string WorkFolder => Path.Combine(Path.GetTempPath(), "mavc-ng-update");

    /// <summary>The folder the running program lives in. It must be writable to install an update there.</summary>
    public static string InstallFolder => AppContext.BaseDirectory.TrimEnd('\\', '/');

    /// <summary>The program file that is running.</summary>
    public static string AppFile => Environment.ProcessPath ?? Path.Combine(InstallFolder, "MavcNg.exe");

    /// <summary>
    /// Whether the running copy can update itself: it must sit in a folder the user may write to, and not be a build
    /// folder of the project.
    /// </summary>
    public static bool CanInstallHere(out string reason)
    {
        string folder = InstallFolder;
        if (folder.Contains(@"\bin\Debug", StringComparison.OrdinalIgnoreCase) || folder.Contains(@"\bin\Release", StringComparison.OrdinalIgnoreCase))
        {
            reason = "This copy runs from a build folder. Install a release instead.";
            return false;
        }
        try
        {
            string probe = Path.Combine(folder, $".write-test-{Environment.ProcessId}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            reason = "MAVC-NG is in a folder that needs administrator rights, so it cannot update itself. Run the installer from the release page; your settings stay.";
            return false;
        }
        reason = "";
        return true;
    }

    /// <summary>
    /// Downloads the release zip, checks its SHA-256 against the release's hash file, unpacks it and checks that it holds
    /// a newer MavcNg.exe. Returns the folder with the new files. Throws <see cref="UpdateException"/> with a message for the user.
    /// </summary>
    public static async Task<string> DownloadAsync(ReleaseInfo release, Version current, IProgress<int>? progress, CancellationToken cancel)
    {
        if (release.ZipUrl is null || release.HashUrl is null)
            throw new UpdateException("This release has no installable download. Open the release page to get it.");
        if (!UpdateChecker.IsTrusted(release.ZipUrl) || !UpdateChecker.IsTrusted(release.HashUrl))
            throw new UpdateException("The download address is not from the MAVC-NG project, so it was not used.");

        try
        {
            if (Directory.Exists(WorkFolder)) Directory.Delete(WorkFolder, recursive: true);
            Directory.CreateDirectory(WorkFolder);
            string zipPath = Path.Combine(WorkFolder, UpdateChecker.ZipName);

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MAVC-NG-updater");

            string hashText = await http.GetStringAsync(release.HashUrl, cancel).ConfigureAwait(false);
            string? expected = ParseHash(hashText);
            if (expected is null) throw new UpdateException("The release's checksum file could not be read.");

            using (HttpResponseMessage response = await http.GetAsync(release.ZipUrl, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long? total = response.Content.Headers.ContentLength;
                await using Stream source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                await using FileStream target = File.Create(zipPath);
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                    done += read;
                    if (total is > 0) progress?.Report((int)(done * 100 / total.Value));
                }
            }

            string actual;
            await using (FileStream stream = File.OpenRead(zipPath))
                actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancel).ConfigureAwait(false));
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new UpdateException("The download does not match its checksum, so it was not installed.");

            string files = Path.Combine(WorkFolder, "files");
            ZipFile.ExtractToDirectory(zipPath, files);
            string exe = Path.Combine(files, "MavcNg.exe");
            if (!File.Exists(exe)) throw new UpdateException("The download does not contain MAVC-NG.");

            string? fileVersion = FileVersionInfo.GetVersionInfo(exe).FileVersion;
            if (!Version.TryParse(fileVersion, out Version? downloaded) || !UpdateChecker.Newer(downloaded, current))
                throw new UpdateException("The download is not a newer version, so it was not installed.");
            return files;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            throw new UpdateException(ex is TaskCanceledException ? "The download took too long." : $"The update could not be downloaded ({ex.Message}).");
        }
    }

    /// <summary>The hash from a ".sha256" file: the first word, as 64 hex digits. Null for anything else.</summary>
    public static string? ParseHash(string text)
    {
        string first = text.Split(new[] { ' ', '\t', '\r', '\n', '*' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return first.Length == 64 && first.All(Uri.IsHexDigit) ? first.ToUpperInvariant() : null;
    }

    /// <summary>
    /// Starts the script that replaces the files once this program has exited, and starts the new version after that.
    /// The caller exits the program right after.
    /// </summary>
    public static void StartSwap(string newFiles)
    {
        string script = Path.Combine(WorkFolder, "update.ps1");
        File.WriteAllText(script, SwapScript);
        string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MAVC-NG", "update.log");
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);

        string exe = AppFile;
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (string arg in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script,
                     "-ProcessId", Environment.ProcessId.ToString(), "-Source", newFiles, "-Target", InstallFolder, "-Exe", exe, "-Log", log })
            start.ArgumentList.Add(arg);
        Process.Start(start);
    }

    private const string SwapScript = """
        param([int]$ProcessId, [string]$Source, [string]$Target, [string]$Exe, [string]$Log)
        function Say($m) { Add-Content -Path $Log -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') update: $m" }
        try {
            Say "waiting for MAVC-NG ($ProcessId) to exit"
            $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
            if ($p) { $null = $p.WaitForExit(30000) }
            Start-Sleep -Milliseconds 700
            robocopy $Source $Target /E /NFL /NDL /NJH /NJS /NP /R:10 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { Say "copying failed (robocopy $LASTEXITCODE); the old version stays" } else { Say "new files copied to $Target" }
        } catch { Say "error: $_" }
        Start-Process -FilePath $Exe
        Start-Sleep -Seconds 2
        Remove-Item -Recurse -Force (Split-Path $Source) -ErrorAction SilentlyContinue
        """;
}

/// <summary>An update step failed; the message is for the user.</summary>
public sealed class UpdateException : Exception
{
    public UpdateException(string message) : base(message) { }
}
