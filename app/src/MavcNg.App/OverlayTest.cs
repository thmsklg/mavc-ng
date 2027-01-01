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
    private sealed record Case(string Style, bool Background, int Scale, string Place, double X, double Y, int Level, bool Needle, bool Number = true, bool Name = true, bool All = false,
        bool Index = true, string Text = "#FFFFFF", string Bar = "", string Halo = "text", int HaloSize = 6, string HaloColor = "#000000", string BackColor = "#202020", double Sound = 0);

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
        // All five knobs at once, with knob 3 highlighted, in each style.
        foreach (string style in new[] { "dial", "ring", "bar", "both" })
            cases.Add(new Case(style, true, 60, "All", 100, 100, 70, false, All: true));
        // The colours, the halo and the knob number.
        cases.Add(new Case("dial", false, 100, "HaloAll", 100, 100, 64, false, Halo: "all", HaloSize: 10));
        cases.Add(new Case("dial", false, 100, "HaloOff", 100, 100, 64, false, Halo: "off"));
        cases.Add(new Case("dial", false, 100, "NoIndex", 100, 100, 64, false, Index: false));
        cases.Add(new Case("dial", true, 100, "Colours", 100, 100, 64, false, Text: "#FFE08A", Bar: "#E8590C", BackColor: "#1B2A4A"));
        cases.Add(new Case("both", false, 100, "DarkOnLight", 100, 100, 64, false, Text: "#101010", Halo: "all", HaloColor: "#FFFFFF", HaloSize: 8));
        cases.Add(new Case("bar", false, 100, "BarNoIndex", 100, 100, 64, false, Index: false, Halo: "all"));
        cases.Add(new Case("dial", true, 100, "Needle0", 100, 100, 0, true));
        cases.Add(new Case("dial", true, 100, "Needle100", 100, 100, 100, true));

        // The live sound level, in each style, and over a light colour.
        foreach (string style in new[] { "dial", "ring", "bar", "both" })
            cases.Add(new Case(style, true, 100, "Sound", 100, 100, 64, true, Sound: 0.6));
        cases.Add(new Case("dial", true, 100, "SoundOnWhite", 100, 100, 64, false, Bar: "#FFFFFF", Sound: 0.6));
        cases.Add(new Case("dial", true, 60, "SoundAll", 100, 100, 70, false, All: true, Sound: 0.6));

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
                           $"content width {overlay.ContentWidth:0}");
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
            var look = new OverlayLook(c.Style, c.Needle, c.Number, true, c.Name, c.Background, c.Scale / 100.0, 0.6,
                c.Index, c.Text, c.BackColor, c.Bar, c.Halo, c.HaloSize, c.HaloColor, c.Sound > 0);
            if (c.All)
                overlay.ShowKnobs(Enumerable.Range(0, 5).Select(i => new OverlayKnob(i + 1, $"Knob {i + 1}", (i + 1) * 18)).ToList(), 2, look, c.X, c.Y, 30);
            else
                overlay.ShowLevel(new OverlayKnob(c.Level == 64 ? 12 : 1, null, c.Level), look, c.X, c.Y, 30);
            overlay.ShowSound(Enumerable.Repeat(c.Sound, 12).ToArray());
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
