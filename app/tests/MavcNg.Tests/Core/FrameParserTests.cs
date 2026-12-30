using MavcNg.Core.Knobs;
using MavcNg.Core.Protocol;
using Xunit;

namespace MavcNg.Tests.Core;

public class FrameParserTests
{
    /// <summary>A parser that has heard from a box that sends raw readings.</summary>
    private static FrameParser Parser()
    {
        var parser = new FrameParser();
        parser.Feed("V,4#");
        return parser;
    }

    [Fact]
    public void ParsesSingleFrame()
    {
        var parser = Parser();
        var frames = parser.Feed("A,57#");
        Assert.Equal(new[] { new KnobFrame(0, 57) }, frames);
    }

    [Fact]
    public void ParsesStreamOfFrames()
    {
        var parser = Parser();
        var frames = parser.Feed("A,57#B,0#C,100#");
        Assert.Equal(new[] { new KnobFrame(0, 57), new KnobFrame(1, 0), new KnobFrame(2, 100) }, frames);
    }

    [Fact]
    public void AssemblesFrameSplitAcrossChunks()
    {
        var parser = Parser();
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
    [InlineData("A,4096")]   // out of range
    [InlineData("A,+5")]     // signs are not accepted
    public void RejectsInvalidFrames(string body)
    {
        Assert.False(FrameParser.TryParse(body, out _));
    }

    [Fact]
    public void GarbageBeforeFrameDoesNotBreakNextFrame()
    {
        var parser = Parser();
        var frames = parser.Feed("\u0001ÿ??,,,#B,42#");
        Assert.Equal(new[] { new KnobFrame(1, 42) }, frames);
    }

    [Fact]
    public void OverlongFrameIsDiscardedAndParserResynchronises()
    {
        var parser = Parser();
        string noise = new string('x', 100);
        var frames = parser.Feed(noise + "#C,7#");
        Assert.Equal(new[] { new KnobFrame(2, 7) }, frames);
    }

    [Fact]
    public void FrameWithoutEndMarkerIsNotEmittedUntilTerminated()
    {
        var parser = Parser();
        Assert.Empty(parser.Feed("D,99"));
        Assert.Equal(new[] { new KnobFrame(3, 99) }, parser.Feed("#"));
    }

    [Fact]
    public void AcceptsTheWholeRawRange() =>
        Assert.Equal(new[] { new KnobFrame(0, 0), new KnobFrame(1, 4095) }, Parser().Feed("A,0#B,4095#"));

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
    public void FramesBeforeTheVersionAreIgnored()
    {
        var parser = new FrameParser();
        Assert.Empty(parser.Feed("A,57#"));
        Assert.Equal(new[] { new KnobFrame(0, 57) }, parser.Feed("V,4#A,57#"));
    }

    [Fact]
    public void VersionIsFoundAfterNoise()
    {
        var parser = new FrameParser();
        Assert.Equal(new[] { new KnobFrame(0, 57) }, parser.Feed(new string('x', 100) + "V,4#A,57#"));
    }

    [Fact]
    public void ABoxThatNeverAnswersIsReadAsPercent()
    {
        var parser = new FrameParser();
        parser.AssumePercent();
        Assert.Equal(2048, Assert.Single(parser.Feed("A,50#")).Value);
    }
}
