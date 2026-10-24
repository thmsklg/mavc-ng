using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class PresetConfigTests
{
    [Fact]
    public void KnobsAndDefaultSurviveSaveAndLoad()
    {
        var source = new AppConfig();
        source.Presets.Add(new PresetConfig { Name = "Boss", Percent = 10, Knobs = { 4 }, Hotkey = "Ctrl+Alt+Shift+E" });
        source.Presets.Add(new PresetConfig { Name = "Normal", Percent = 80, IsDefault = true, Targets = { TargetEntry.From(KnobTarget.Master) } });

        AppConfig loaded = AppConfig.FromJson(source.ToJson());

        Assert.Equal(new[] { 4 }, loaded.Presets[0].Knobs);
        Assert.False(loaded.Presets[0].IsDefault);
        Assert.True(loaded.Presets[1].IsDefault);
    }

    [Fact]
    public void OlderPresetsHaveNoKnobsAndAreNotTheDefault()
    {
        AppConfig loaded = AppConfig.FromJson("{ \"presets\": [ { \"name\": \"Old\", \"percent\": 20 } ] }");
        Assert.Empty(loaded.Presets[0].Knobs);
        Assert.False(loaded.Presets[0].IsDefault);
    }
}
