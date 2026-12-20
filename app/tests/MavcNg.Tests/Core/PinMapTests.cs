using MavcNg.Core.Knobs;

namespace MavcNg.Tests.Core;

public class PinMapTests
{
    [Fact]
    public void TheStandardPinsAreAllAllowedAndDifferent()
    {
        Assert.All(PinMap.Defaults, p => Assert.Contains(p, PinMap.Allowed));
        Assert.Equal(PinMap.Defaults.Count, PinMap.Defaults.Distinct().Count());
    }

    [Fact]
    public void ChoosingAFreePinChangesOnlyThatKnob()
    {
        int[] map = PinMap.Choose(new[] { 36, 39, 34 }, 3, 1, 33);
        Assert.Equal(new[] { 36, 33, 34 }, map);
    }

    [Fact]
    public void ChoosingAPinAnotherKnobHasSwapsThem()
    {
        int[] map = PinMap.Choose(new[] { 36, 39, 34 }, 3, 0, 34);
        Assert.Equal(new[] { 34, 39, 36 }, map);
    }

    [Fact]
    public void AKnobWithoutAPinGetsAFreeOne()
    {
        // two pins known, three knobs: choosing for knob 1 fills knob 2 with a pin nobody uses
        int[] map = PinMap.Choose(new[] { 36, 39 }, 3, 1, 25);
        Assert.Equal(3, map.Length);
        Assert.Equal(3, map.Distinct().Count());
        Assert.All(map, p => Assert.Contains(p, PinMap.Allowed));
        Assert.Equal(25, map[1]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(12)]
    public void StandardPinsForAnyNumberOfKnobsAreUnique(int count)
    {
        int[] map = PinMap.ForCount(count);
        Assert.Equal(count, map.Distinct().Count());
        Assert.Equal(PinMap.Defaults.Take(count), map.Take(Math.Min(count, 5)));
    }

    [Fact]
    public void FramesAreWrittenAndReadBack()
    {
        Assert.Equal("W,36,4,25#", PinMap.Format(new[] { 36, 4, 25 }));
        Assert.True(PinMap.TryParse("W,36,4,25", out int[] pins));
        Assert.Equal(new[] { 36, 4, 25 }, pins);
    }

    [Theory]
    [InlineData("")]
    [InlineData("V,2")]
    [InlineData("W,")]
    [InlineData("W,36,")]
    [InlineData("W,36,36")]   // a pin twice
    [InlineData("W,12")]      // a boot pin
    [InlineData("W,x")]
    public void BadFramesAreRefused(string body) => Assert.False(PinMap.TryParse(body, out _));

    [Fact]
    public void LiveReadingsAreReadPerPin()
    {
        Assert.True(PinMap.TryParseReadings("R,36:54,39:0,4:100", out var readings));
        Assert.Equal(54, readings[36]);
        Assert.Equal(0, readings[39]);
        Assert.Equal(100, readings[4]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("R,")]
    [InlineData("R,36")]
    [InlineData("R,36:101")]
    [InlineData("R,12:5")]   // not an allowed pin
    [InlineData("W,36:5")]
    public void BadReadingsAreRefused(string body) => Assert.False(PinMap.TryParseReadings(body, out _));
}
