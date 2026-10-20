using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class TargetTests
{
    [Fact]
    public void FocusedAndOtherAppsHaveReadableNames()
    {
        Assert.Equal("Focused app", KnobTarget.Focused.ToString());
        Assert.Equal("Other apps", KnobTarget.OtherApps.ToString());
    }

    [Fact]
    public void FocusedAndOtherAppsSurviveAConfigRoundTrip()
    {
        var config = new AppConfig();
        config.Knobs[0].SetTarget(KnobTarget.Focused);
        config.Knobs[1].SetTarget(KnobTarget.OtherApps);

        AppConfig loaded = AppConfig.FromJson(config.ToJson());

        Assert.Equal(KnobTarget.Focused, loaded.Knobs[0].Target);
        Assert.Equal(KnobTarget.OtherApps, loaded.Knobs[1].Target);
    }
}
