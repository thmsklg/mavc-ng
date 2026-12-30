using MavcNg.App.Services;

namespace MavcNg.Tests.App;

public class AppVersionTests
{
    [Theory]
    [InlineData("2026.1230.4+cf2daaec14753b4297295a07960f8b069564e817", false, "Version 2026.1230.4")]
    [InlineData("2026.1230.4", false, "Version 2026.1230.4")]
    [InlineData("2.0.0+cf2daaec14753b4297295a07960f8b069564e817", true, "Dev build cf2daae")]
    [InlineData("2.0.0", true, "Dev build")]   // built outside Git
    public void AReleaseShowsItsNumberAndADevBuildItsCommit(string build, bool dev, string expected) =>
        Assert.Equal(expected, AppVersion.Describe(build, dev));
}
