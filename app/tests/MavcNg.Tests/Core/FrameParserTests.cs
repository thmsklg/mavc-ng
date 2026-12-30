using MavcNg.Core.Knobs;
using MavcNg.Core.Protocol;
using Xunit;

namespace MavcNg.Tests.Core;

public class FrameParserTests
{
    [Fact]
    public void ParsesSingleFrame()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("a,57#");
        Assert.Equal(new[] { new KnobFrame(0, 57) }, frames);
    }

    [Fact]
    public void ParsesStreamOfFrames()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("a,57#b,0#c,100#");
        Assert.Equal(new[] { new KnobFrame(0, 57), new KnobFrame(1, 0), new KnobFrame(2, 100) }, frames);
    }

    [Fact]
    public void AssemblesFrameSplitAcrossChunks()
    {
        var parser = new FrameParser();
        Assert.Empty(parser.Feed("a,5"));
        Assert.Equal(new[] { new KnobFrame(0, 57) }, parser.Feed("7#"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("A57")]      // missing separator
    [InlineData("Z,10")]     // unknown knob letter
    [InlineData("q,10")]     // unknown knob letter
    [InlineData("A,abc")]    // not a number
    [InlineData("A,-1")]     // negative
    [InlineData("a,4096")]   // out of range
    [InlineData("A,+5")]     // signs are not accepted
    public void RejectsInvalidFrames(string body)
    {
        Assert.False(FrameParser.TryParse(body, out _));
    }

    [Fact]
    public void GarbageBeforeFrameDoesNotBreakNextFrame()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("\u0001ÿ??,,,#b,42#");
        Assert.Equal(new[] { new KnobFrame(1, 42) }, frames);
    }

    [Fact]
    public void OverlongFrameIsDiscardedAndParserResynchronises()
    {
        var parser = new FrameParser();
        string noise = new string('x', 100);
        var frames = parser.Feed(noise + "#c,7#");
        Assert.Equal(new[] { new KnobFrame(2, 7) }, frames);
    }

    [Fact]
    public void FrameWithoutEndMarkerIsNotEmittedUntilTerminated()
    {
        var parser = new FrameParser();
        Assert.Empty(parser.Feed("d,99"));
        Assert.Equal(new[] { new KnobFrame(3, 99) }, parser.Feed("#"));
    }

    [Fact]
    public void AcceptsTheWholeRawRange() =>
        Assert.Equal(new[] { new KnobFrame(0, 0), new KnobFrame(15, 4095) }, new FrameParser().Feed("a,0#p,4095#"));

    [Fact]
    public void OlderFirmwarePercentagesBecomeRawReadings()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("V,3#A,0#B,50#C,100#D,101#");
        Assert.Equal(new[] { 0, 2048, 4095 }, frames.Select(f => f.Value));
        for (int percent = 0; percent <= 100; percent++)
            Assert.Equal(percent, KnobMath.ToPercent(Assert.Single(parser.Feed($"A,{percent}#")).Value));
    }

    [Fact]
    public void ALowRawReadingIsNotReadAsPercent() =>
        Assert.Equal(new[] { new KnobFrame(0, 95) }, new FrameParser().Feed("a,95#"));
}
