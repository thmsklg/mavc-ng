using System.Diagnostics;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using MavcNg.Core.Protocol;

namespace MavcNg.Tests.Performance;

/// <summary>
/// Time budgets for the work that runs on every knob movement or every edit. Each budget is many times what the
/// work needs on an ordinary PC, so normal noise does not fail them; a real slowdown (an accidental O(n²), a
/// lock, file access in a hot path) does.
/// </summary>
[Collection(TimingTests.Name)]
public class HotPathTests
{
    /// <summary>The raw reading a knob gives at this position.</summary>
    private static int Raw(int percent) => KnobMath.FromPercent(percent);

    private const int Runs = 5;

    /// <summary>The fastest of a few runs: the first one includes compiling, and whatever else the PC does only ever adds time.</summary>
    private static TimeSpan Time(Action work) => Enumerable.Range(0, Runs).Min(_ =>
    {
        var watch = Stopwatch.StartNew();
        work();
        return watch.Elapsed;
    });

    [Fact]
    public void ParsingAKnobStreamIsFast()
    {
        // 100,000 frames: about half an hour of all five knobs turning at the firmware's 50 frames per second.
        var stream = new System.Text.StringBuilder();
        for (int i = 0; i < 100_000; i++) stream.Append((char)('a' + i % 5)).Append(',').Append(i % 4096).Append('#');
        string text = stream.ToString();

        int frames = 0;
        TimeSpan took = Time(() => frames = new FrameParser().Feed(text).Count);

        Assert.Equal(100_000, frames);
        Assert.True(took < TimeSpan.FromMilliseconds(300), $"parsing took {took.TotalMilliseconds:0} ms");
    }

    [Fact]
    public void CalibratingAReadingIsFast()
    {
        var c = new Calibration(Raw(4), Raw(96), DeadZonePercent: 3, Curve: 1.4, DeadZoneEndPercent: 5);
        long sum = 0;
        TimeSpan took = Time(() => { for (int i = 0; i < 1_000_000; i++) sum += c.Apply(i % 4096); });
        Assert.True(sum > 0);
        Assert.True(took < TimeSpan.FromMilliseconds(300), $"one million readings took {took.TotalMilliseconds:0} ms");
    }

    /// <summary>A config bigger than anyone will have: 16 knobs with several targets each, many presets and apps.</summary>
    private static AppConfig BigConfig()
    {
        var config = AppConfig.FromJson("{ \"knobCount\": 16 }");
        for (int k = 0; k < 16; k++)
        {
            config.Knobs[k].SetTargets(Enumerable.Range(0, 6).Select(i => KnobTarget.ForApplication($"app{k}-{i}")));
            config.Knobs[k].Name = $"Knob name {k}";
            config.Knobs[k].Calibration = new Calibration(Raw(3), Raw(97), 2, 1.2, 4, Measured: true);
        }
        for (int p = 0; p < 40; p++)
            config.Presets.Add(new PresetConfig { Name = $"Preset {p}", Knobs = { p % 16 }, Hotkey = $"Ctrl+Alt+F{p % 12 + 1}" });
        config.KnownApps = Enumerable.Range(0, 300).Select(i => $"known{i}").ToList();
        return config;
    }

    [Fact]
    public void LoadingAndSavingTheConfigIsFast()
    {
        string json = BigConfig().ToJson();
        TimeSpan took = Time(() =>
        {
            for (int i = 0; i < 20; i++) AppConfig.FromJson(json).ToJson();
        });
        // 20 load-and-save rounds; the app does one at start.
        Assert.True(took < TimeSpan.FromMilliseconds(500), $"20 rounds took {took.TotalMilliseconds:0} ms");
    }

    [Fact]
    public void CheckingForUnsavedChangesIsFastEnoughForEveryEdit()
    {
        // The app serialises the whole config to tell whether anything is unsaved, after every edit.
        // It has to stay far below one frame (16 ms) so typing and dragging never stutter.
        AppConfig config = BigConfig();
        TimeSpan took = Time(() =>
        {
            for (int i = 0; i < 100; i++) config.ToJson();
        });
        double each = took.TotalMilliseconds / 100;
        Assert.True(each < 4, $"one check took {each:0.00} ms");
    }

    private static readonly string[] Names = Enumerable.Range(0, 400).Select(i => $"app{i}.exe").ToArray();

    [Fact]
    public void BlacklistLookupsAreFast()
    {
        var hidden = new HiddenApps(Enumerable.Range(0, 200).Select(i => $"app{i}"));
        bool any = false;
        TimeSpan took = Time(() => { for (int i = 0; i < 100_000; i++) any |= hidden.Contains(Names[i % Names.Length]); });
        Assert.True(any);
        Assert.True(took < TimeSpan.FromMilliseconds(400), $"100,000 lookups took {took.TotalMilliseconds:0} ms");
    }
}
