using System.Diagnostics;
using System.Globalization;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

/// <summary>
/// Starts the real app with <c>--startup-check</c> on a throwaway config and fails when the window takes too long to
/// appear. The app writes the time from process start to the first drawn frame, then exits by itself.
/// </summary>
[Collection(TimingTests.Name)]
public class StartupTests
{
    /// <summary>Generous for a debug build on a cold start; a healthy start is well under two seconds. A shared CI machine gets more room.</summary>
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(Environment.GetEnvironmentVariable("CI") == "true" ? 20 : 4);

    private static string AppExe()
    {
        // The test runs from tests/MavcNg.Tests/bin/<Configuration>/<tfm>/; the app is built next to it.
        string here = AppContext.BaseDirectory;
        string configuration = new DirectoryInfo(here).Parent!.Name;
        string exe = Path.GetFullPath(Path.Combine(here, "..", "..", "..", "..", "..", "src", "MavcNg.App", "bin", configuration,
            "net10.0-windows", "MavcNg.exe"));
        Assert.True(File.Exists(exe), $"app not built at {exe}");
        return exe;
    }

    [Fact]
    public void AppStartsQuicklyWithAFullConfig()
    {
        string folder = Directory.CreateTempSubdirectory("mavc-startup-").FullName;
        try
        {
            // Eight knobs with targets and names, so the cards, lists and presets all have something to build.
            var config = AppConfig.FromJson("{ \"knobCount\": 8 }");
            for (int k = 0; k < 8; k++)
            {
                config.Knobs[k].SetTargets(new[] { KnobTarget.ForApplication($"app{k}"), KnobTarget.OtherApps });
                config.Knobs[k].Name = $"Knob {k}";
            }
            config.Presets.Add(new PresetConfig { Name = "Boss", Knobs = { 4 } });
            string configFile = Path.Combine(folder, "config.json");
            File.WriteAllText(configFile, config.ToJson());
            string report = Path.Combine(folder, "startup.txt");

            using var app = Process.Start(new ProcessStartInfo(AppExe())
            {
                ArgumentList = { "--config", configFile, "--startup-check", report },
                UseShellExecute = false,
            })!;
            bool exited = app.WaitForExit(30_000);
            if (!exited) app.Kill(entireProcessTree: true);

            Assert.True(exited, "the app did not finish its startup check within 30 s");
            Assert.True(File.Exists(report), "the app wrote no startup time");
            double ms = double.Parse(File.ReadAllText(report), CultureInfo.InvariantCulture);
            Assert.True(ms < Budget.TotalMilliseconds, $"the window took {ms:0} ms to appear (budget {Budget.TotalMilliseconds:0} ms)");
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }
}
