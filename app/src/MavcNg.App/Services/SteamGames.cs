using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MavcNg.App.Services;

/// <summary>The name of a game from the folder Steam put it in: games often have a program name nobody knows, and no other name in the file.</summary>
public static class SteamGames
{
    private static readonly string Library = Path.Combine("steamapps", "common") + Path.DirectorySeparatorChar;

    /// <summary>The game a program file belongs to, or null when Steam did not install it.</summary>
    public static string? NameFromPath(string? programFile)
    {
        int library = programFile?.IndexOf(Path.DirectorySeparatorChar + Library, StringComparison.OrdinalIgnoreCase) ?? -1;
        if (library < 0) return null;
        string inside = programFile![(library + 1 + Library.Length)..];
        int end = inside.IndexOf(Path.DirectorySeparatorChar);
        return end > 0 ? inside[..end] : null;
    }

    /// <summary>The file a running program was started from, or null when Windows does not tell. Asks for as little as possible, so it also works for games with cheat protection.</summary>
    public static string? FileOf(int processId)
    {
        const uint queryLimitedInformation = 0x1000;
        nint process = OpenProcess(queryLimitedInformation, false, processId);
        if (process == 0) return null;
        try
        {
            var path = new StringBuilder(1024);
            int length = path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
        }
        finally { CloseHandle(process); }
    }

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool inherit, int processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(nint process, int flags, StringBuilder path, ref int length);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);
}
