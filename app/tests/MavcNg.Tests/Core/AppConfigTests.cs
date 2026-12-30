using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class AppConfigTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mavc-ng-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void DefaultsHaveFiveUnassignedKnobs()
    {
        var config = new AppConfig();
        Assert.Equal(AppConfig.DefaultKnobCount, config.Knobs.Count);
        Assert.All(config.Knobs, k => Assert.Empty(k.ResolvedTargets));
    }

    [Fact]
    public void RoundTripKeepsTargetsAndReverseFlags()
    {
        var config = new AppConfig();
        config.Knobs[0].SetTargets(new[] { KnobTarget.Master });
        config.Knobs[1].SetTargets(new[] { KnobTarget.ForApplication("discord") });
        config.Knobs[1].Reverse = true;

        AppConfig loaded = AppConfig.FromJson(config.ToJson());

        Assert.Equal(KnobTarget.Master, loaded.Knobs[0].ResolvedTargets.Single());
        Assert.Equal(KnobTarget.ForApplication("discord"), loaded.Knobs[1].ResolvedTargets.Single());
        Assert.True(loaded.Knobs[1].Reverse);
        Assert.Empty(loaded.Knobs[2].ResolvedTargets);
    }

    [Fact]
    public void FromJsonPadsMissingKnobs()
    {
        AppConfig loaded = AppConfig.FromJson("{ \"serialPort\": \"COM7\", \"knobs\": [] }");
        Assert.Equal("COM7", loaded.SerialPort);
        Assert.Equal(AppConfig.DefaultKnobCount, loaded.Knobs.Count);
    }

    [Fact]
    public void LoadReturnsDefaultsAndErrorForCorruptFile()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{ this is not json");

        AppConfig config = AppConfig.Load(path, out string? error);

        Assert.NotNull(error);
        Assert.Equal(AppConfig.DefaultKnobCount, config.Knobs.Count);
    }

    [Fact]
    public void CorruptFileIsMovedAsideNotOverwritten()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{ this is not json");

        AppConfig.Load(path, out _);

        Assert.False(File.Exists(path));
        string[] kept = Directory.GetFiles(_dir, "config.corrupt-*.json");
        Assert.Single(kept);
        Assert.Equal("{ this is not json", File.ReadAllText(kept[0]));
    }

    [Fact]
    public void LoadOfMissingFileIsNotAnError()
    {
        AppConfig config = AppConfig.Load(Path.Combine(_dir, "missing.json"), out string? error);
        Assert.Null(error);
        Assert.Equal(AppConfig.DefaultKnobCount, config.Knobs.Count);
    }

    [Fact]
    public void SaveWritesFileAndLeavesNoTempFile()
    {
        string path = Path.Combine(_dir, "config.json");
        var config = new AppConfig { SerialPort = "COM9" };
        config.Knobs[3].SetTargets(new[] { KnobTarget.Master });

        config.Save(path);

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
        AppConfig loaded = AppConfig.Load(path, out string? error);
        Assert.Null(error);
        Assert.Equal("COM9", loaded.SerialPort);
        Assert.Equal(KnobTarget.Master, loaded.Knobs[3].ResolvedTargets.Single());
    }

    [Fact]
    public void ACalibrationSavedInPercentBecomesRawReadings()
    {
        var config = AppConfig.FromJson("{ \"knobs\": [ { \"calibrationMin\": 4, \"calibrationMax\": 96, \"calibrationMid\": 50 } ] }");
        var expected = (KnobMath.FromPercent(4), KnobMath.FromPercent(96), (int?)KnobMath.FromPercent(50));

        var c = config.Knobs[0].Calibration;
        Assert.Equal(expected, (c.Min, c.Max, c.Mid));

        // Saved once in raw readings, it is not converted again.
        var again = AppConfig.FromJson(config.ToJson()).Knobs[0].Calibration;
        Assert.Equal(expected, (again.Min, again.Max, again.Mid));
    }
}
