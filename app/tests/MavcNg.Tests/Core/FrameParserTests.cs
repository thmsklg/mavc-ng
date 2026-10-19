using MavcNg.Core.Protocol;
using Xunit;

namespace MavcNg.Tests.Core;

public class FrameParserTests
{
    [Fact]
    public void ParsesSingleFrame()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("A,57#");
        Assert.Equal(new[] { new KnobFrame(0, 57) }, frames);
    }

    [Fact]
    public void ParsesStreamOfFrames()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("A,57#B,0#C,100#");
        Assert.Equal(new[] { new KnobFrame(0, 57), new KnobFrame(1, 0), new KnobFrame(2, 100) }, frames);
    }

    [Fact]
    public void AssemblesFrameSplitAcrossChunks()
    {
        var parser = new FrameParser();
        Assert.Empty(parser.Feed("A,5"));
        Assert.Equal(new[] { new KnobFrame(0, 57) }, parser.Feed("7#"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("A57")]      // missing separator
    [InlineData("Z,10")]     // unknown knob letter
    [InlineData("a,10")]     // lower case is not a knob
    [InlineData("A,abc")]    // not a number
    [InlineData("A,-1")]     // negative
    [InlineData("A,101")]    // out of range
    [InlineData("A,+5")]     // signs are not accepted
    public void RejectsInvalidFrames(string body)
    {
        Assert.False(FrameParser.TryParse(body, out _));
    }

    [Fact]
    public void GarbageBeforeFrameDoesNotBreakNextFrame()
    {
        var parser = new FrameParser();
        var frames = parser.Feed("\u0001ÿ??,,,#B,42#");
        Assert.Equal(new[] { new KnobFrame(1, 42) }, frames);
    }

    [Fact]
    public void OverlongFrameIsDiscardedAndParserResynchronises()
    {
        var parser = new FrameParser();
        string noise = new string('x', 100);
        var frames = parser.Feed(noise + "#C,7#");
        Assert.Equal(new[] { new KnobFrame(2, 7) }, frames);
    }

    [Fact]
    public void FrameWithoutEndMarkerIsNotEmittedUntilTerminated()
    {
        var parser = new FrameParser();
        Assert.Empty(parser.Feed("D,99"));
        Assert.Equal(new[] { new KnobFrame(3, 99) }, parser.Feed("#"));
    }
}
