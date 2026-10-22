using System.IO;

namespace MavcNg.App.Services;

/// <summary>
/// A small diagnostic log at %LOCALAPPDATA%\MAVC-NG\mixer.log. It records when a knob has a target but the
/// mixer finds no matching audio session to change, so a silent "does nothing" can be explained.
/// Messages are throttled so the file stays small.
/// </summary>
public static class MixerLog
{
    private static readonly string Path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MAVC-NG", "mixer.log");
    private static readonly Dictionary<string, DateTime> LastWrite = new();
    private static readonly object Lock = new();

    public static void Throttled(string key, string message, TimeSpan every)
    {
        lock (Lock)
        {
            if (LastWrite.TryGetValue(key, out var last) && DateTime.Now - last < every) return;
            LastWrite[key] = DateTime.Now;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
                File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch (IOException)
            {
                // logging must never stop the mixer
            }
        }
    }
}
