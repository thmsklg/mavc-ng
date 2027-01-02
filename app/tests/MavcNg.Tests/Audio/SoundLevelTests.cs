using MavcNg.App.ViewModels;
using MavcNg.Audio;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.Audio;

public class SoundLevelTests
{
    private static readonly HashSet<string> Claimed = new(StringComparer.OrdinalIgnoreCase) { "music" };

    [Fact]
    public void EachKindOfTargetMeansItsPrograms()
    {
        Func<string, bool>? Apps(KnobTarget target, string? focused = "game") => AudioMixer.AppsOf(target, Claimed, () => focused);

        Assert.True(Apps(KnobTarget.ForApplication("Music"))!("music"));
        Assert.False(Apps(KnobTarget.ForApplication("Music"))!("game"));
        Assert.True(Apps(KnobTarget.Focused)!("Game"));
        Assert.False(Apps(KnobTarget.Focused, focused: null)!("game"));
        Assert.True(Apps(KnobTarget.OtherApps)!("game"));
        Assert.False(Apps(KnobTarget.OtherApps)!("Music"));
        Assert.Null(Apps(KnobTarget.Master));
        Assert.Null(Apps(KnobTarget.AllMicrophones));
    }

    [Fact]
    public void EachKindOfTargetMeansItsMicrophones()
    {
        Func<string, bool>? Mics(KnobTarget target, string? standard = "Desk") => AudioMixer.MicrophonesOf(target, () => standard);

        Assert.True(Mics(KnobTarget.Microphone)!("Desk"));
        Assert.False(Mics(KnobTarget.Microphone)!("Headset"));
        Assert.False(Mics(KnobTarget.Microphone, standard: null)!("Desk"));
        Assert.True(Mics(KnobTarget.ForMicrophone("headset"))!("Headset"));
        Assert.True(Mics(KnobTarget.AllMicrophones)!("Headset"));
        Assert.Null(Mics(KnobTarget.Master));
    }

    [Fact]
    public void TheLiveLevelRisesAtOnceAndSinksToZero()
    {
        var knob = new KnobViewModel(0, new KnobSettings(), []);
        knob.SetSound(1, true);
        Assert.Equal(1, knob.SoundLevel);
        knob.SetSound(0, true);
        Assert.InRange(knob.SoundLevel, 0.5, 0.99);
        for (int i = 0; i < 40; i++) knob.SetSound(0, true);
        Assert.Equal(0, knob.SoundLevel);
        knob.SetSound(1, true);
        knob.ClearSound();
        Assert.Equal(0, knob.SoundLevel);
    }

    [Fact]
    public void TheOverlayGetsTheLoudnessWhenTheSliderDoesNotShowIt()
    {
        var knob = new KnobViewModel(0, new KnobSettings(), []);
        knob.SetSound(1, inSlider: false);
        Assert.Equal(0, knob.SoundLevel);
        Assert.Equal(1, knob.Loudness);
    }

    [Fact]
    public void TheLiveLevelIsOnUntilSomeoneTurnsItOff()
    {
        AppConfig old = AppConfig.FromJson("{}");   // files from before the setting
        Assert.True(old.ShowSoundLevels && old.OverlaySound);
        AppConfig off = AppConfig.FromJson(new AppConfig { ShowSoundLevels = false, OverlaySound = false }.ToJson());
        Assert.False(off.ShowSoundLevels || off.OverlaySound);
    }

    [Fact]
    public void LessPowerIsOffUntilSomeoneTurnsItOnAndKeepsTheOwnChoices()
    {
        Assert.False(AppConfig.FromJson("{}").LessPower);
        AppConfig on = AppConfig.FromJson(new AppConfig { LessPower = true }.ToJson());
        Assert.True(on.LessPower && on.ShowSoundLevels && on.OverlaySound);
    }
}
