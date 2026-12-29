using MavcNg.Core.Knobs;

namespace MavcNg.Tests.Core;

public class PinMapTests
{
    /// <summary>What a classic ESP32 box reports, in its order.</summary>
    private static readonly int[] Usable = { 36, 39, 34, 35, 32, 33, 25, 26, 27, 14, 13, 4 };

    [Fact]
    public void ChoosingAFreePinChangesOnlyThatKnob()
    {
        int[] map = PinMap.Choose(new[] { 36, 39, 34 }, 3, 1, 33, Usable);
        Assert.Equal(new[] { 36, 33, 34 }, map);
    }

    [Fact]
    public void ChoosingAPinAnotherKnobHasSwapsThem()
    {
        int[] map = PinMap.Choose(new[] { 36, 39, 34 }, 3, 0, 34, Usable);
        Assert.Equal(new[] { 34, 39, 36 }, map);
    }

    [Fact]
    public void AKnobWithoutAPinGetsAFreeOne()
    {
        // two pins known, three knobs: choosing for knob 1 fills knob 2 with a pin nobody uses
        int[] map = PinMap.Choose(new[] { 36, 39 }, 3, 1, 25, Usable);
        Assert.Equal(3, map.Length);
        Assert.Equal(3, map.Distinct().Count());
        Assert.All(map, p => Assert.Contains(p, Usable));
        Assert.Equal(25, map[1]);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(12, 12)]
    [InlineData(16, 12)]   // more knobs than the box has pins
    public void TheStandardPinsAreTheFirstOnesTheBoxReports(int knobs, int pins) =>
        Assert.Equal(Usable.Take(pins), PinMap.ForCount(knobs, Usable));

    [Fact]
    public void MoreKnobsThanPinsNeverFails()
    {
        int[] map = PinMap.Choose(Usable, 16, 2, 4, Usable);
        Assert.Equal(12, map.Length);
        Assert.Equal(4, map[2]);
        Assert.Equal(34, map[11]);   // swapped
        Assert.Equal(Usable, PinMap.Choose(Usable, 16, 14, 4, Usable));   // knob 15 cannot have a pin
    }

    [Fact]
    public void AnotherChipsPinsWorkToo()
    {
        int[] other = { 1, 2, 3, 4, 5 };
        Assert.Equal(new[] { 1, 2, 3 }, PinMap.ForCount(3, other));
        Assert.Equal(new[] { 1, 5, 3 }, PinMap.Choose(new[] { 1, 2, 3 }, 3, 1, 5, other));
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
    [InlineData("W,100")]     // no such pin
    [InlineData("W,x")]
    public void BadFramesAreRefused(string body) => Assert.False(PinMap.TryParse(body, out _));

    [Fact]
    public void LiveReadingsAreReadPerPin()
    {
        Assert.True(PinMap.TryParseReadings("R,36:54,39:0,4:100", out var readings));
        Assert.Equal(new[] { (36, 54), (39, 0), (4, 100) }, readings);   // in the box's order
    }

    [Theory]
    [InlineData("")]
    [InlineData("R,")]
    [InlineData("R,36")]
    [InlineData("R,36:101")]
    [InlineData("R,100:5")]      // no such pin
    [InlineData("R,36:5,36:6")]  // a pin twice
    [InlineData("W,36:5")]
    public void BadReadingsAreRefused(string body) => Assert.False(PinMap.TryParseReadings(body, out _));
}
