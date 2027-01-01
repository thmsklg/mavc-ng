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
        knob.SetSound(1);
        Assert.Equal(1, knob.SoundLevel);
        knob.SetSound(0);
        Assert.InRange(knob.SoundLevel, 0.5, 0.99);
        for (int i = 0; i < 40; i++) knob.SetSound(0);
        Assert.Equal(0, knob.SoundLevel);
        knob.SetSound(1);
        knob.ClearSound();
        Assert.Equal(0, knob.SoundLevel);
    }

    [Fact]
    public void TheLiveLevelIsOnUntilSomeoneTurnsItOff()
    {
        Assert.True(AppConfig.FromJson("{}").ShowSoundLevels);   // files from before the setting
        Assert.False(AppConfig.FromJson(new AppConfig { ShowSoundLevels = false }.ToJson()).ShowSoundLevels);
    }
}
