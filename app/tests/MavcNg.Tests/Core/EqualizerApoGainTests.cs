using System.Globalization;
using MavcNg.Audio;
using Xunit;

namespace MavcNg.Tests.Core;

public class EqualizerApoGainTests
{
    private const string EndpointId = "{0.0.1.00000000}.{02163f84-f121-4428-a6a7-d511acac84a0}";

    [Fact]
    public void DeviceGuidIsTheLastPartOfTheEndpointId()
    {
        Assert.Equal("{02163f84-f121-4428-a6a7-d511acac84a0}", EqualizerApoGain.DeviceGuid(EndpointId));
    }

    [Fact]
    public void ConfigBlockOnlyTouchesThisMicrophone()
    {
        string block = EqualizerApoGain.ConfigBlock(EndpointId);
        Assert.Contains("Device: {02163f84-f121-4428-a6a7-d511acac84a0}", block);
        Assert.Contains($"Include: {EqualizerApoGain.GainFile}", block);
        // Back to all devices afterwards, so lines the user adds below keep their meaning.
        Assert.EndsWith("Device: all\r\n", block);
    }

    [Fact]
    public void GainUsesADotWhateverTheLanguage()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Contains("Preamp: 3.5 dB", EqualizerApoGain.GainText(3.52));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
