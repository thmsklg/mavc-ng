using MavcNg.App.Services;

namespace MavcNg.Tests.App;

public class UpdateTests
{
    private const string Download = "https://github.com/thmsklg/mavc-ng/releases/download/v2.1.0/";

    private static string Release(string tag = "v2.1.0", bool prerelease = false, string zip = Download + "MAVC-NG-win-x64.zip",
        string hash = Download + "MAVC-NG-win-x64.zip.sha256") => $$"""
        { "tag_name": "{{tag}}", "prerelease": {{(prerelease ? "true" : "false")}}, "html_url": "https://github.com/thmsklg/mavc-ng/releases/tag/{{tag}}", "body": "Notes",
          "assets": [
            { "name": "MAVC-NG-win-x64.zip", "browser_download_url": "{{zip}}" },
            { "name": "MAVC-NG-win-x64.zip.sha256", "browser_download_url": "{{hash}}" } ] }
        """;

    [Fact]
    public void ANewerReleaseIsOfferedWithItsFiles()
    {
        UpdateResult result = UpdateChecker.Evaluate(new Version(2, 0, 0, 0), Release(), previews: false);
        Assert.True(result.Available);
        Assert.Equal("2.1.0", result.LatestVersion);
        Assert.Equal(Download + "MAVC-NG-win-x64.zip", result.Release?.ZipUrl);
        Assert.Equal(Download + "MAVC-NG-win-x64.zip.sha256", result.Release?.HashUrl);
    }

    [Theory]
    [InlineData("v2.0.0")]
    [InlineData("v1.9.9")]
    public void TheSameOrAnOlderReleaseIsNotOffered(string tag) =>
        Assert.False(UpdateChecker.Evaluate(new Version(2, 0, 0, 0), Release(tag), previews: false).Available);

    [Theory]
    [InlineData("2027.101.3", true)]   // from the time before the month had a zero
    [InlineData("2027.0102.0", true)]
    [InlineData("2027.0102.1", false)]
    public void AMonthWithAZeroIsComparedAsANumberAndShownAsWritten(string current, bool offered)
    {
        UpdateResult result = UpdateChecker.Evaluate(Version.Parse(current), Release("v2027.0102.1"), previews: false);
        Assert.Equal(offered, result.Available);
        Assert.Equal("2027.0102.1", result.LatestVersion);
    }

    [Fact]
    public void APreReleaseIsNotOffered() =>
        Assert.False(UpdateChecker.Evaluate(new Version(2, 0, 0, 0), Release(prerelease: true), previews: false).Available);

    [Theory]
    [InlineData(false, "2.1.0")]
    [InlineData(true, "2.3.0")]
    public void PreviewsAreOnlyOfferedToThoseWhoWantThem(bool previews, string offered)
    {
        // not in order, and with a tag that is no version
        string list = $"[{Release("v2.1.0")},{Release("v2.3.0", prerelease: true)},{Release("v2.2.0", prerelease: true)},{Release("nightly")}]";
        Assert.Equal(offered, UpdateChecker.Evaluate(new Version(2, 0, 0, 0), list, previews).LatestVersion);
    }

    [Fact]
    public void AStableReleaseNewerThanEveryPreviewIsOfferedForPreviewsToo() =>
        Assert.Equal("2.4.0", UpdateChecker.Evaluate(new Version(2, 3, 0, 0), $"[{Release("v2.4.0")},{Release("v2.3.0", prerelease: true)}]", previews: true).LatestVersion);

    [Fact]
    public void GoingBackToStableNeverOffersAnOlderVersion()
    {
        UpdateResult result = UpdateChecker.Evaluate(new Version(2, 3, 0, 0), Release("v2.1.0"), previews: false);
        Assert.False(result.Available);
        Assert.Equal("Your version is newer than the latest release, 2.1.0.", result.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("[ 1 ]")]
    [InlineData("{}")]
    [InlineData("{ \"tag_name\": \"latest\" }")]
    public void UnreadableAnswersOfferNothing(string json) =>
        Assert.False(UpdateChecker.Evaluate(new Version(2, 0, 0, 0), json, previews: false).Available);

    [Fact]
    public void DownloadsFromAnotherAddressAreNotTrusted()
    {
        UpdateResult result = UpdateChecker.Evaluate(new Version(2, 0, 0, 0),
            Release(zip: "https://example.com/MAVC-NG-win-x64.zip", hash: "http://github.com/thmsklg/mavc-ng/releases/download/v2.1.0/MAVC-NG-win-x64.zip.sha256"), previews: false);
        Assert.True(result.Available);   // it is a newer version, but there is nothing safe to download
        Assert.Null(result.Release?.ZipUrl);
        Assert.Null(result.Release?.HashUrl);
    }

    [Fact]
    public void TheFourthVersionNumberDoesNotMatter()
    {
        Assert.False(UpdateChecker.Newer(new Version(2, 0, 0), new Version(2, 0, 0, 0)));
        Assert.True(UpdateChecker.Newer(new Version(2, 0, 1), new Version(2, 0, 0, 0)));
        // dated releases: year.MMDD.number, newer than 2.0.0 and ordered by date, then by number
        Assert.True(UpdateChecker.Newer(new Version(2026, 1220, 0), new Version(2, 0, 0, 0)));
        Assert.True(UpdateChecker.Newer(new Version(2026, 1220, 1), new Version(2026, 1220, 0, 0)));
        Assert.True(UpdateChecker.Newer(new Version(2027, 105, 0), new Version(2026, 1220, 3, 0)));
    }

    [Fact]
    public void AChecksumFileIsReadByItsFirstWord()
    {
        string hash = new('a', 64);
        Assert.Equal(hash.ToUpperInvariant(), UpdateInstaller.ParseHash($"{hash}  MAVC-NG-win-x64.zip\n"));
        Assert.Equal(hash.ToUpperInvariant(), UpdateInstaller.ParseHash($"{hash} *MAVC-NG-win-x64.zip"));
        Assert.Null(UpdateInstaller.ParseHash("tooshort file"));
        Assert.Null(UpdateInstaller.ParseHash(new string('z', 64)));
        Assert.Null(UpdateInstaller.ParseHash(""));
    }

    [Fact]
    public void OldConfigFilesCheckForUpdatesByDefault() =>
        Assert.True(MavcNg.Core.Config.AppConfig.FromJson("{ \"accent\": \"blue\" }").CheckForUpdates);

    [Fact]
    public void OldConfigFilesGetStableReleasesOnly() =>
        Assert.False(MavcNg.Core.Config.AppConfig.FromJson("{ \"accent\": \"blue\" }").PreviewUpdates);
}
