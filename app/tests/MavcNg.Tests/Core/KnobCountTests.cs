using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class KnobCountTests
{
    [Fact]
    public void MissingKnobCountMeansFiveKnobs()
    {
        AppConfig config = AppConfig.FromJson("{ \"knobs\": [] }");
        Assert.Equal(5, config.KnobCount);
        Assert.Equal(5, config.Knobs.Count);
    }

    [Fact]
    public void KnobListIsPaddedToTheCount()
    {
        AppConfig config = AppConfig.FromJson("{ \"knobCount\": 8, \"knobs\": [ { \"reverse\": true } ] }");
        Assert.Equal(8, config.Knobs.Count);
        Assert.True(config.Knobs[0].Reverse);
    }

    [Fact]
    public void KnobListIsTrimmedToTheCount()
    {
        var source = new AppConfig();
        source.Knobs[0].SetTargets(new[] { KnobTarget.Master });
        string json = source.ToJson().Replace("\"knobCount\": 5", "\"knobCount\": 3");

        AppConfig config = AppConfig.FromJson(json);

        Assert.Equal(3, config.Knobs.Count);
        Assert.Equal(KnobTarget.Master, config.Knobs[0].ResolvedTargets.Single());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-4, 1)]
    [InlineData(99, AppConfig.MaxKnobCount)]
    public void KnobCountIsClamped(int stored, int expected)
    {
        AppConfig config = AppConfig.FromJson($"{{ \"knobCount\": {stored} }}");
        Assert.Equal(expected, config.KnobCount);
        Assert.Equal(expected, config.Knobs.Count);
    }

    [Theory]
    [InlineData("TopLeft", 0, 0)]
    [InlineData("TopRight", 100, 0)]
    [InlineData("BottomLeft", 0, 100)]
    [InlineData("BottomRight", 100, 100)]
    public void OldCornerBecomesPosition(string corner, double x, double y)
    {
        AppConfig config = AppConfig.FromJson($"{{ \"overlayCorner\": \"{corner}\" }}");
        Assert.Equal(x, config.OverlayX);
        Assert.Equal(y, config.OverlayY);
    }

    [Fact]
    public void SavedPositionWinsAndIsClamped()
    {
        AppConfig config = AppConfig.FromJson("{ \"overlayCorner\": \"TopLeft\", \"overlayX\": 37, \"overlayY\": 140 }");
        Assert.Equal(37, config.OverlayX);
        Assert.Equal(100, config.OverlayY);
    }

    [Fact]
    public void NamedAndAllMicrophonesSurviveSaveAndLoad()
    {
        var source = new AppConfig();
        source.Knobs[4].SetTargets(new[] { KnobTarget.ForMicrophone("External Mic (Razer Seiren Mini)"), KnobTarget.AllMicrophones });
        source.Knobs[4].Name = "Voice";

        AppConfig loaded = AppConfig.FromJson(source.ToJson());

        Assert.Equal(new[] { KnobTarget.ForMicrophone("External Mic (Razer Seiren Mini)"), KnobTarget.AllMicrophones }, loaded.Knobs[4].ResolvedTargets);
        Assert.Equal("Voice", loaded.Knobs[4].Name);
        Assert.Equal("Default microphone", KnobTarget.Microphone.ToString());
        Assert.Equal("External Mic (Razer Seiren Mini)", KnobTarget.ForMicrophone("External Mic (Razer Seiren Mini)").ToString());
    }

    [Fact]
    public void MicrophoneTargetSurvivesSaveAndLoad()
    {
        var source = new AppConfig();
        source.Knobs[1].SetTargets(new[] { KnobTarget.Microphone, KnobTarget.ForApplication("System sounds") });

        AppConfig loaded = AppConfig.FromJson(source.ToJson());

        Assert.Equal(new[] { KnobTarget.Microphone, KnobTarget.ForApplication("System sounds") }, loaded.Knobs[1].ResolvedTargets);
        Assert.Equal("Default microphone", KnobTarget.Microphone.ToString());
    }
}
