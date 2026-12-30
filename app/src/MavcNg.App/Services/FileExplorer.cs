using System.Diagnostics;
using System.IO;

namespace MavcNg.App.Services;

/// <summary>Shows a file in the Windows file explorer.</summary>
public static class FileExplorer
{
    /// <summary>Opens the file's folder with the file selected. A file that is not there yet just opens its folder.</summary>
    public static void Show(string file)
    {
        file = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        Process.Start("explorer.exe", Arguments(file))?.Dispose();
    }

    /// <summary>What Explorer is started with. It reads its own quoting, so the path is quoted here.</summary>
    public static string Arguments(string file) =>
        File.Exists(file) ? $"/select,\"{file}\"" : $"\"{Path.GetDirectoryName(file)}\"";
}
