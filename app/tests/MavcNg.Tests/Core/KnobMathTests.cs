using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class KnobMathTests
{
    [Theory]
    [InlineData(0, 0f)]
    [InlineData(50, 0.5f)]
    [InlineData(100, 1f)]
    public void ForwardKnobMapsLinearly(int raw, float expected)
    {
        Assert.Equal(expected, KnobMath.ToVolume(raw, reverse: false), precision: 3);
    }

    [Theory]
    [InlineData(0, 1f)]
    [InlineData(25, 0.75f)]
    [InlineData(100, 0f)]
    public void ReversedKnobInvertsTheRange(int raw, float expected)
    {
        Assert.Equal(expected, KnobMath.ToVolume(raw, reverse: true), precision: 3);
    }

    [Fact]
    public void OutOfRangeValuesAreClamped()
    {
        Assert.Equal(0f, KnobMath.ToVolume(-20, reverse: false));
        Assert.Equal(1f, KnobMath.ToVolume(250, reverse: false));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(50, 2)]
    [InlineData(100, 4)]
    public void MeterSegmentsAreWithinRange(int raw, int expected)
    {
        Assert.Equal(expected, KnobMath.MeterSegments(raw));
    }
}
