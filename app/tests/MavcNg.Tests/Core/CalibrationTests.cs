using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class CalibrationTests
{
    [Fact]
    public void IdentityLeavesValuesUnchanged()
    {
        Assert.Equal(0, Calibration.Identity.Apply(0));
        Assert.Equal(55, Calibration.Identity.Apply(55));
        Assert.Equal(100, Calibration.Identity.Apply(100));
    }

    [Fact]
    public void MeasuredRangeIsStretchedToFullScale()
    {
        var c = new Calibration(4, 96);
        Assert.Equal(0, c.Apply(4));
        Assert.Equal(100, c.Apply(96));
        Assert.Equal(50, c.Apply(50));
    }

    [Fact]
    public void ValuesOutsideTheMeasuredRangeAreClamped()
    {
        var c = new Calibration(10, 90);
        Assert.Equal(0, c.Apply(2));
        Assert.Equal(100, c.Apply(98));
    }

    [Fact]
    public void TooNarrowRangeIsIgnored()
    {
        var c = new Calibration(50, 55);
        Assert.False(c.IsValid);
        Assert.Equal(52, c.Apply(52));
    }

    [Fact]
    public void RecorderFindsExtremesOfASweep()
    {
        var r = new CalibrationRecorder();
        Assert.False(r.HasSamples);
        foreach (int v in new[] { 7, 40, 93, 61, 12 })
            r.Add(v);
        Assert.Equal(new Calibration(7, 93), r.Result());
    }

    [Fact]
    public void RecorderClampsInputs()
    {
        var r = new CalibrationRecorder();
        r.Add(-5);
        r.Add(140);
        Assert.Equal(new Calibration(0, 100), r.Result());
    }
}

public class HiddenAppsTests
{
    [Fact]
    public void MatchingIgnoresCaseAndExeSuffix()
    {
        var hidden = new HiddenApps(new[] { "Discord.exe" });
        Assert.True(hidden.Contains("discord"));
        Assert.True(hidden.Contains("DISCORD.EXE"));
        Assert.False(hidden.Contains("spotify"));
    }

    [Fact]
    public void AddIgnoresDuplicatesAndEmptyNames()
    {
        var hidden = new HiddenApps();
        Assert.True(hidden.Add("audiodg"));
        Assert.False(hidden.Add("AUDIODG.exe"));
        Assert.False(hidden.Add("   "));
        Assert.Single(hidden.Names);
    }

    [Fact]
    public void RemoveWorksAcrossSpelling()
    {
        var hidden = new HiddenApps(new[] { "steam" });
        Assert.True(hidden.Remove("Steam.exe"));
        Assert.Empty(hidden.Names);
    }

    [Fact]
    public void FilterDropsHiddenNames()
    {
        var hidden = new HiddenApps(new[] { "audiodg" });
        Assert.Equal(new[] { "spotify" }, hidden.Filter(new[] { "audiodg", "spotify" }).ToList());
    }
}
