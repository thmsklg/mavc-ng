using Microsoft.Win32;

namespace MavcNg.App.Services;

/// <summary>
/// The entry Windows lists under Installed apps. The installer writes it (tools/Installer.iss); an update inside the
/// app only swaps the files, so the version in the entry is corrected at the next start.
/// </summary>
public static class InstalledEntry
{
    /// <summary>Inno Setup names the key after its AppId.</summary>
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MAVC-NG_is1";
    private const string VersionValue = "DisplayVersion";

    public static void Refresh()
    {
        using RegistryKey? entry = Registry.CurrentUser.OpenSubKey(Key, writable: true);
        if (entry is not null) Refresh(entry, UpdateInstaller.InstallFolder, AppVersion.Release);
    }

    /// <summary>Only the installed copy corrects its entry: one unpacked from the zip somewhere else leaves it alone.</summary>
    public static void Refresh(RegistryKey entry, string folder, string version)
    {
        if (entry.GetValue("InstallLocation") is not string installed) return;
        if (!string.Equals(installed.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
        if (entry.GetValue(VersionValue) as string != version) entry.SetValue(VersionValue, version);
    }
}
