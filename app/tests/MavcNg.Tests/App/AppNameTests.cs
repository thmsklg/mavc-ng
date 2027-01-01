using MavcNg.App.Services;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

public class AppNameTests
{
    [Theory]
    [InlineData(@"E:\SteamLibrary\steamapps\common\Deep Rock Galactic\FSD\Binaries\Win64\FSD-Win64-Shipping.exe", "Deep Rock Galactic")]
    [InlineData(@"C:\Program Files (x86)\Steam\SteamApps\Common\Brawlhalla\Brawlhalla.exe", "Brawlhalla")]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe", null)]
    [InlineData(@"E:\steamapps\common\tool.exe", null)]
    [InlineData(null, null)]
    public void AGameIsNamedAfterItsSteamFolder(string? file, string? name) => Assert.Equal(name, SteamGames.NameFromPath(file));

    [Fact]
    public void ARunningProgramTellsItsFile() => Assert.Equal(Environment.ProcessPath, SteamGames.FileOf(Environment.ProcessId), ignoreCase: true);

    [Fact]
    public void ATargetShowsTheNameOfTheGameAndKeepsItsProgram()
    {
        KnobTarget target = KnobTarget.ForApplication("names-test-Shipping");
        Assert.Equal("names-test-Shipping", target.ToString());
        AppNames.Learn(new Dictionary<string, string> { ["Names-Test-Shipping"] = "Names Test" });
        Assert.Equal("Names Test", target.ToString());
        Assert.Equal("names-test-Shipping", target.Name);

        // A second program of the same game
        AppNames.Learn(new Dictionary<string, string> { ["names-test-crash"] = "Names Test" });
        Assert.Equal("Names Test (names-test-crash)", KnobTarget.ForApplication("names-test-crash").ToString());
        Assert.Equal("Names Test (names-test-Shipping)", target.ToString());
    }

    [Fact]
    public void NamesSurviveARestart()
    {
        Assert.Empty(AppConfig.FromJson("{}").AppNames);   // files from before the names
        var config = new AppConfig { AppNames = { ["FSD-Win64-Shipping"] = "Deep Rock Galactic" } };
        Assert.Equal(config.AppNames, AppConfig.FromJson(config.ToJson()).AppNames);
    }
}
