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
        Assert.Equal(expected, KnobMath.ToVolume(raw), precision: 3);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(25, 75)]
    [InlineData(100, 0)]
    public void ReversedKnobInvertsTheRange(int position, int expected)
    {
        Assert.Equal(expected, KnobMath.ToLevel(position, reverse: true));
        Assert.Equal(position, KnobMath.ToLevel(position, reverse: false));
    }

    [Fact]
    public void OutOfRangeValuesAreClamped()
    {
        Assert.Equal(0f, KnobMath.ToVolume(-20));
        Assert.Equal(1f, KnobMath.ToVolume(250));
    }

    [Fact]
    public void AReadingIsDrawnAsAPartOfItsWholeRange()
    {
        Assert.Equal(0, KnobMath.ToShare(KnobMath.RawMin));
        Assert.Equal(1, KnobMath.ToShare(KnobMath.RawMax));
        Assert.Equal(0.5, KnobMath.ToShare(KnobMath.RawMax / 2), 3);
        Assert.Equal(1, KnobMath.ToShare(9999));
    }
}
