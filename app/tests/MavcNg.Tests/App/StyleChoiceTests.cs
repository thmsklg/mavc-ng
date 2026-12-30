using HouseStyle.Themes;
using MavcNg.App.Themes;
using MavcNg.Core.Config;

namespace MavcNg.Tests.App;

/// <summary>The chosen style and its changed parts: what is kept, and what an old or broken config gives.</summary>
public class StyleChoiceTests
{
    [Fact]
    public void OldAndUnknownStylesAreTheDefault()
    {
        AppConfig old = AppConfig.FromJson("""{ "accent": "violet", "styleParts": null }""");
        StyleChoice choice = StyleChoice.Read(old.Style, old.StyleParts);
        Assert.Equal(ThemeStyles.Styles[0].Name, choice.Style.Name);
        Assert.Empty(choice.Changes);
        Assert.Equal(ThemeStyles.Styles[0].Name, StyleChoice.Read("no such style", null).Style.Name);
    }

    [Fact]
    public void OnlyAStyleOtherThanTheDefaultIsSaved()
    {
        Assert.Equal("", StyleChoice.Read("", null).SavedName);
        Assert.Equal("", StyleChoice.Read(ThemeStyles.Styles[0].Name, null).SavedName);
        Assert.Equal("soft", StyleChoice.Read("soft", null).SavedName);
    }

    [Fact]
    public void OnlyChangedPartsAreKept()
    {
        StyleChoice choice = StyleChoice.Read("classic", null).With("corners", "round").With("size", "compact");
        Assert.Equal("round", choice.OptionOf("corners"));
        Assert.Equal("lines", choice.OptionOf("window"));       // the style's own
        choice = choice.With("corners", "sharp");               // back to what Classic has anyway
        Assert.Equal("size", Assert.Single(choice.Changes).Key);
        Assert.Empty(StyleChoice.Read("soft", new Dictionary<string, string> { ["corners"] = "wavy", ["nonsense"] = "x" }).Changes);
    }

    [Fact]
    public void TheChoiceSurvivesSaving()
    {
        var config = new AppConfig { Style = "bold", StyleParts = new() { ["fields"] = "line" } };
        AppConfig read = AppConfig.FromJson(config.ToJson());
        Assert.Equal("bold", read.Style);
        Assert.Equal("line", StyleChoice.Read(read.Style, read.StyleParts).OptionOf("fields"));
    }
}
