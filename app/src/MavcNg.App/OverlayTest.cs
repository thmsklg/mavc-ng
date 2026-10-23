using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace MavcNg.App;

/// <summary>
/// Developer check for the overlay: "MavcNg.exe --overlay-test &lt;folder&gt;" shows the real overlay window in every
/// style, with and without the background, at several sizes and in several places. It saves a screenshot of the screen
/// around each one (with a margin, so clipping shows), writes a report of the window and card sizes, and exits.
/// </summary>
public static class OverlayTest
{
    /// <summary>One overlay to show. Place is a name for the file; X and Y (0..100) are where it goes.</summary>
    private sealed record Case(string Style, bool Background, int Scale, string Place, double X, double Y, int Level, bool Needle, bool Number = true, bool Name = true);

    public static void Run(System.Windows.Application app, string folder)
    {
        Directory.CreateDirectory(folder);
        var cases = new List<Case>();
        foreach (string style in new[] { "dial", "ring", "bar", "both" })
            foreach (bool background in new[] { true, false })
                foreach (int scale in new[] { 60, 100, 150 })
                    cases.Add(new Case(style, background, scale, "BottomRight", 100, 100, 100, false));
        cases.Add(new Case("dial", true, 60, "BottomRight", 100, 100, 7, true));
        cases.Add(new Case("dial", true, 60, "TopLeft", 0, 0, 50, false));
        cases.Add(new Case("dial", true, 100, "Centre", 50, 50, 50, false));
        cases.Add(new Case("bar", true, 100, "X25-Y80", 25, 80, 40, false));
        cases.Add(new Case("both", true, 60, "TopRight", 100, 0, 3, false));
        // Each style without the percentage, without the knob name, and with neither.
        foreach (string style in new[] { "dial", "ring", "bar", "both" })
        {
            cases.Add(new Case(style, true, 100, "NoNumber", 100, 100, 64, false, Number: false));
            cases.Add(new Case(style, true, 100, "NoName", 100, 100, 64, false, Name: false));
            cases.Add(new Case(style, true, 100, "Neither", 100, 100, 64, false, Number: false, Name: false));
        }
        cases.Add(new Case("dial", true, 100, "Needle0", 100, 100, 0, true));
        cases.Add(new Case("dial", true, 100, "Needle100", 100, 100, 100, true));

        var overlay = new OverlayWindow();
        var report = new List<string>();
        int index = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        bool shown = false;
        timer.Tick += (_, _) =>
        {
            if (shown)
            {
                // The previous case has been on screen for a moment: capture it, then move on.
                Case done = cases[index];
                string name = $"{index:00}-{done.Style}-{(done.Background ? "bg" : "nobg")}-{done.Scale}-{done.Place}-{done.Level}.png";
                report.Add($"{name}  window {overlay.Left:0},{overlay.Top:0} {overlay.ActualWidth:0}x{overlay.ActualHeight:0}  " +
                           $"card {overlay.Card.ActualWidth:0}x{overlay.Card.ActualHeight:0}");
                Capture(overlay, Path.Combine(folder, name));
                index++;
                shown = false;
                if (index >= cases.Count)
                {
                    timer.Stop();
                    File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
                    overlay.Close();
                    app.Shutdown();
                }
                return;
            }

            Case c = cases[index];
            overlay.ShowLevel(c.Level == 64 ? 12 : 1, c.Level, c.X, c.Y, c.Style, 30, c.Needle, c.Number, true, c.Background, false, c.Scale / 100.0, 0.6, c.Name);
            shown = true;
        };
        timer.Start();
    }

    /// <summary>Saves the screen around the overlay, 24 px beyond each edge, in device pixels.</summary>
    private static void Capture(Window window, string file)
    {
        DpiScale dpi = VisualTreeHelper.GetDpi(window);
        int x = (int)Math.Floor((window.Left - 24) * dpi.DpiScaleX);
        int y = (int)Math.Floor((window.Top - 24) * dpi.DpiScaleY);
        int w = (int)Math.Ceiling((window.ActualWidth + 48) * dpi.DpiScaleX);
        int h = (int)Math.Ceiling((window.ActualHeight + 48) * dpi.DpiScaleY);
        using var bitmap = new System.Drawing.Bitmap(w, h);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
            g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h));
        bitmap.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }
}
