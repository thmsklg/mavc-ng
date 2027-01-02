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

    /// <summary>What the live level shows for each of these peaks, in decibels below full loudness, once it has settled.</summary>
    private static List<double> Shown(params double[] peaks)
    {
        var live = new LiveLevel();
        var shown = new List<double>();
        for (int i = 0; i < 200; i++)
        {
            live.Add((float)Math.Pow(10, -peaks[i % peaks.Length] / 20));
            if (i >= 100) shown.Add(live.Value);
        }
        return shown;
    }

    [Fact]
    public void EvenlyLoudMusicMovesTheLiveLevelAndASteadyToneDoesNot()
    {
        // Peaks as Windows reports them for a modern song in iTunes: all within 3 dB
        List<double> music = Shown(21.2, 21.3, 21.4, 22.4, 23.0, 23.8, 24.2, 22.5);
        Assert.True(music.Max() - music.Min() > 0.25 * music.Max());
        List<double> tone = Shown(21.2);
        Assert.Equal(tone.Min(), tone.Max(), 6);
    }

    [Fact]
    public void ALouderAppStillHasTheLongerLiveLevel()
    {
        Assert.True(Shown(3).Max() > Shown(12).Max());
        Assert.True(Shown(12).Max() > Shown(30).Max());
    }

    [Fact]
    public void AQuietPartAfterALoudOneStaysVisibleAndSilenceDoesNot()
    {
        var live = new LiveLevel();
        live.Add(1);
        for (int i = 0; i < 20; i++) live.Add(0.1f);
        Assert.True(live.Value > 0.1);
        for (int i = 0; i < 20; i++) live.Add(0);
        Assert.Equal(0, live.Value);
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
