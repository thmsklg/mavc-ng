using System.Reflection;

namespace MavcNg.App.Services;

/// <summary>Which MAVC-NG this is. The build adds the Git commit by itself: "2026.1230.4+cf2daaec…".</summary>
public static class AppVersion
{
    private const int ShortCommit = 7;   // as long as Git shows it

    private static Assembly Program => typeof(AppVersion).Assembly;

    /// <summary>The number to compare with a release.</summary>
    public static Version Number => Program.GetName().Version ?? new Version(0, 0);

    private static string Build => Program.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? Number.ToString(3);

    /// <summary>The number as the release is called.</summary>
    public static string Release => Build.Split('+', 2)[0];

    public static string Text(bool dev) => Describe(Build, dev);

    /// <summary>A release shows its number. A development copy shows its commit, because only a release build gets a number.</summary>
    public static string Describe(string build, bool dev)
    {
        string[] parts = build.Split('+', 2);
        if (!dev) return $"Version {parts[0]}";
        return parts.Length == 2 ? $"Dev build {parts[1][..Math.Min(ShortCommit, parts[1].Length)]}" : "Dev build";
    }
}
