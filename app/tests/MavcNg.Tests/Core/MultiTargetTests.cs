using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using Xunit;

namespace MavcNg.Tests.Core;

public class MultiTargetTests
{
    [Fact]
    public void OneKnobCanControlSeveralTargetsAndTheyAllSurviveSaving()
    {
        var config = new AppConfig();
        config.Knobs[0].SetTargets(new[] { KnobTarget.ForApplication("Discord"), KnobTarget.ForApplication("iTunes"), KnobTarget.Master });

        AppConfig loaded = AppConfig.FromJson(config.ToJson());

        Assert.Equal(3, loaded.Knobs[0].ResolvedTargets.Count);
        Assert.Contains(KnobTarget.ForApplication("Discord"), loaded.Knobs[0].ResolvedTargets);
        Assert.Contains(KnobTarget.ForApplication("iTunes"), loaded.Knobs[0].ResolvedTargets);
        Assert.Contains(KnobTarget.Master, loaded.Knobs[0].ResolvedTargets);
    }

    [Fact]
    public void OldSingleTargetFilesAreMovedIntoTheList()
    {
        const string old = """
        { "knobs": [ { "targetKind": "Application", "targetName": "iTunes" }, { "targetKind": "Master" } ] }
        """;

        AppConfig loaded = AppConfig.FromJson(old);

        Assert.Equal(KnobTarget.ForApplication("iTunes"), Assert.Single(loaded.Knobs[0].ResolvedTargets));
        Assert.Equal(KnobTarget.Master, Assert.Single(loaded.Knobs[1].ResolvedTargets));
    }

    [Fact]
    public void ClearingAllTargetsDoesNotBringBackAnOldOne()
    {
        // A knob that was migrated and then cleared must stay empty after a save and reload.
        AppConfig loaded = AppConfig.FromJson("""{ "knobs": [ { "targetKind": "Master" } ] }""");
        loaded.Knobs[0].SetTargets(Array.Empty<KnobTarget>());

        AppConfig again = AppConfig.FromJson(loaded.ToJson());

        Assert.Empty(again.Knobs[0].ResolvedTargets);
    }
}
