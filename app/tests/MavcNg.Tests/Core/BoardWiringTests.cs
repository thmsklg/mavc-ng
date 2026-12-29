using MavcNg.Core.Knobs;

namespace MavcNg.Tests.Core;

public class BoardWiringTests
{
    [Fact]
    public void TheWiringsComeFromTheBox()
    {
        Assert.True(BoardWiring.TryParse("T,0,1,Standard (3.3 V pin),D1 mini (GPIO power)", out var wiring));
        Assert.Equal(new[] { "Standard (3.3 V pin)", "D1 mini (GPIO power)" }, wiring.Names);
        Assert.Equal(0, wiring.Used);
        Assert.Equal(1, wiring.Detected);
        Assert.True(wiring.Mismatch);
        Assert.Equal("T,1#", BoardWiring.Format(1));
    }

    [Fact]
    public void TheDetectedWiringIsNoMismatch()
    {
        Assert.True(BoardWiring.TryParse("T,1,1,A,B", out var wiring));
        Assert.False(wiring.Mismatch);
    }

    [Theory]
    [InlineData("")]
    [InlineData("T,0,0")]
    [InlineData("T,2,0,A,B")]   // no such wiring
    [InlineData("T,0,2,A,B")]
    [InlineData("T,0,0,A,")]
    [InlineData("T,x,0,A")]
    [InlineData("W,0,0,A")]
    public void BadFramesAreRefused(string body) => Assert.False(BoardWiring.TryParse(body, out _));
}
