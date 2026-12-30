using System.Collections.ObjectModel;
using System.Globalization;
using MavcNg.App;
using MavcNg.App.Helpers;
using MavcNg.App.ViewModels;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;

namespace MavcNg.Tests.App;

/// <summary>The knob card and preset logic that the UI binds to, without opening a window.</summary>
public class ViewModelTests
{
    private static KnobViewModel Knob(int index, KnobSettings? settings = null) =>
        new(index, settings ?? new KnobSettings(), new ObservableCollection<KnobTarget>());

    [Fact]
    public void KnobKeepsItsNumberWhenNamed()
    {
        var knob = Knob(1);
        Assert.Equal("#2", knob.IndexText);
        Assert.Equal("Knob 2", knob.Title);
        Assert.Equal("Knob 2", knob.LongTitle);

        knob.Name = "  Voice  ";
        Assert.Equal("Voice", knob.Name);
        Assert.Equal("Voice", knob.Title);
        Assert.Equal("#2 Voice", knob.LongTitle);
    }

    [Fact]
    public void KnobNameIsSaved()
    {
        var knob = Knob(0);
        knob.Name = "Game";
        var settings = new KnobSettings();
        knob.ApplyTo(settings);
        Assert.Equal("Game", settings.Name);
        Assert.Equal("Game", Knob(0, settings).Name);
    }

    [Fact]
    public void CalibrationSwitchKeepsTheValues()
    {
        var settings = new KnobSettings { Calibration = new Calibration(KnobMath.FromPercent(10), KnobMath.FromPercent(90), Measured: true) };
        var knob = Knob(0, settings);
        Assert.True(knob.CalibrationOn);

        knob.CalibrationOn = false;
        Assert.False(knob.CalibrationOn);
        Assert.True(knob.IsCalibrated);                 // still calibrated, just not used
        Assert.Equal(KnobMath.FromPercent(10), knob.Calibration.Min);

        knob.CalibrationOn = true;
        Assert.True(knob.CalibrationOn);
    }

    /// <summary>A reversed knob once changed only the volume, while its slider and percentage still showed the knob's position.</summary>
    [Fact]
    public void AReversedKnobShowsTheReversedLevel()
    {
        var knob = Knob(0, new KnobSettings { Reverse = true });
        knob.SetPhysical(KnobMath.FromPercent(80));
        Assert.Equal(KnobMath.FromPercent(80), knob.Raw);
        Assert.Equal(20, knob.Level);
        Assert.Equal("80%  →  20%", knob.HardwareText);
    }

    [Fact]
    public void ReverseCountsFromTheCalibratedPosition()
    {
        var knob = Knob(0, new KnobSettings { Reverse = true, Calibration = new Calibration(KnobMath.FromPercent(0), KnobMath.FromPercent(80), Measured: true) });
        knob.SetPhysical(KnobMath.FromPercent(80));
        Assert.Equal(0, knob.Level);
    }

    [Fact]
    public void DiscardingReverseTurnsTheShownLevelBack()
    {
        var reversed = Knob(0, new KnobSettings { Reverse = true });
        reversed.SetPhysical(KnobMath.FromPercent(80));
        var rebuilt = Knob(0);
        rebuilt.CopyReadingFrom(reversed);
        Assert.Equal(80, rebuilt.Level);
    }

    [Fact]
    public void CalibrationSwitchDoesNothingOnAnUncalibratedKnob()
    {
        var knob = Knob(0);
        knob.CalibrationOn = true;
        Assert.False(knob.CalibrationOn);
    }

    [Fact]
    public void RebuiltCardKeepsTheReading()
    {
        var old = Knob(0);
        old.SetPhysical(KnobMath.FromPercent(64));
        var rebuilt = Knob(0);
        rebuilt.CopyReadingFrom(old);
        Assert.Equal(KnobMath.FromPercent(64), rebuilt.Raw);
        Assert.Equal(64, rebuilt.Level);
    }

    [Fact]
    public void PresetListsItsKnobsAndTargets()
    {
        var knobs = new[] { Knob(0), Knob(1) };
        knobs[1].Name = "Game";
        var preset = new PresetViewModel(new PresetConfig { Name = "Boss" }, new ObservableCollection<KnobTarget>(), knobs, () => { });
        Assert.Equal("Nothing chosen yet", preset.TargetsText);

        preset.ToggleKnob(1);
        preset.ToggleTarget(KnobTarget.Master);
        Assert.Equal("#2 Game (knob), Master volume", preset.TargetsText);

        preset.ToggleKnob(1);
        Assert.Equal("Master volume", preset.TargetsText);
    }

    [Fact]
    public void PresetSavesKnobsTargetsAndHotkey()
    {
        var preset = new PresetViewModel(new PresetConfig(), new ObservableCollection<KnobTarget>(), Array.Empty<KnobViewModel>(), () => { });
        preset.ToggleKnob(4);
        preset.ToggleTarget(KnobTarget.Master);
        preset.Hotkey = "Ctrl+Alt+Shift+E";
        PresetConfig saved = preset.ToConfig();
        Assert.Equal(new[] { 4 }, saved.Knobs);
        Assert.Single(saved.Targets);
        Assert.Equal("Ctrl+Alt+Shift+E", saved.Hotkey);
    }

    // A global hotkey takes its keys away from all other programs: Shift+Q would eat every capital Q.
    [Theory]
    [InlineData(System.Windows.Input.Key.Q, System.Windows.Input.ModifierKeys.Shift, null)]
    [InlineData(System.Windows.Input.Key.Q, System.Windows.Input.ModifierKeys.None, null)]
    [InlineData(System.Windows.Input.Key.Tab, System.Windows.Input.ModifierKeys.None, null)]
    [InlineData(System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt | System.Windows.Input.ModifierKeys.Shift, "Ctrl+Alt+Shift+E")]
    [InlineData(System.Windows.Input.Key.Q, System.Windows.Input.ModifierKeys.Alt, "Alt+Q")]
    [InlineData(System.Windows.Input.Key.F9, System.Windows.Input.ModifierKeys.None, "F9")]
    public void HotkeysThatWouldBlockTypingAreRefused(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers, string? expected) =>
        Assert.Equal(expected, MavcNg.App.HotkeyHost.FromKey(key, modifiers));

    // The settings keep the key's own name; the screen shows what is printed on the keyboard.
    [Theory]
    [InlineData("Ctrl+Alt+B", "Ctrl+Alt+B")]
    [InlineData("Ctrl+D1", "Ctrl+1")]
    [InlineData("Alt+NumPad5", "Alt+Num 5")]
    [InlineData("Ctrl+Next", "Ctrl+Page Down")]
    [InlineData("F9", "F9")]
    [InlineData("", "")]
    public void HotkeysReadLikeTheKeyboard(string stored, string shown) =>
        Assert.Equal(shown, MavcNg.App.HotkeyHost.Readable(stored));

    // Which character it is depends on the keyboard layout, so only the internal name is ruled out.
    [Fact]
    public void SymbolKeysShowTheirCharacter() =>
        Assert.DoesNotContain("Oem", MavcNg.App.HotkeyHost.Readable("Alt+Oem5"));

    // With the knobs numbered from the right, the first knob on screen is the last input of the knob box.
    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(5, false, 5)]
    [InlineData(0, true, 5)]
    [InlineData(5, true, 0)]
    public void PinRowsFollowTheKnobOrder(int knob, bool reversed, int input) =>
        Assert.Equal(input, PinRow.InputOf(knob, 6, reversed));

    [Fact]
    public void ChoosingAPinReportsTheInputNotTheNumberShown()
    {
        (int Input, string Pin)? chosen = null;
        var row = new PinRow(Knob(0), 5, "36", (i, p) => chosen = (i, p));
        row.Pin = "36";
        Assert.Null(chosen);
        row.Pin = "39";
        Assert.Equal((5, "39"), chosen);
    }

    // Every logo needs an icon file for every theme and accent; a missing one would stop the app when that theme is picked.
    [Fact]
    public void EveryLogoHasAnIconForEveryThemeAndAccent()
    {
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack;   // makes "pack:" addresses known, as a running app does
        string dir = AppContext.BaseDirectory;
        while (!System.IO.Directory.Exists(System.IO.Path.Combine(dir, "src", "MavcNg.App", "Resources")))
            dir = System.IO.Path.GetDirectoryName(dir.TrimEnd('\\', '/'))!;
        foreach (var logo in MavcNg.App.Themes.Logo.All)
            foreach (var mode in HouseStyle.Themes.ThemePalettes.Modes)
                foreach (var accent in HouseStyle.Themes.ThemePalettes.Accents)
                {
                    var uri = HouseStyle.Themes.ThemePalettes.IconUri(logo, HouseStyle.Themes.ThemePalettes.Resolve(mode), accent);
                    string file = System.IO.Path.Combine(dir, "src", "MavcNg.App", "Resources", System.IO.Path.GetFileName(uri.LocalPath));
                    Assert.True(System.IO.File.Exists(file), $"{logo.Name}/{mode.Name}/{accent.Name}: {file}");
                }
    }

    [Theory]
    [InlineData("{}", "knob")]
    [InlineData("{ \"logo\": \"legacy\" }", "legacy")]
    [InlineData("{ \"logo\": \"no such logo\" }", "knob")]
    public void TheLogoComesFromTheSettings(string json, string expected) =>
        Assert.Equal(expected, MavcNg.App.Themes.Logo.ByName(MavcNg.Core.Config.AppConfig.FromJson(json).Logo).Name);

    [Fact]
    public void ABusyPortIsExplainedInPlainWords() =>
        Assert.Equal("another program is using it", MavcNg.App.Services.SerialService.WhyNot(new UnauthorizedAccessException("Access to the path 'COM3' is denied.")));

    [Fact]
    public void RefusedHotkeySaysWhyUntilTheNextOne()
    {
        var preset = new PresetViewModel(new PresetConfig(), new ObservableCollection<KnobTarget>(), Array.Empty<KnobViewModel>(), () => { });
        preset.RefuseHotkey();
        Assert.StartsWith("Add Ctrl, Alt or Win", preset.HotkeyText);
        preset.Hotkey = "Ctrl+Alt+Shift+E";
        Assert.Equal("Ctrl+Alt+Shift+E", preset.HotkeyText);
    }

    [Fact]
    public void PresetChangesReportThemselves()
    {
        int changes = 0;
        var preset = new PresetViewModel(new PresetConfig(), new ObservableCollection<KnobTarget>(), Array.Empty<KnobViewModel>(), () => changes++);
        preset.Percent = 30;
        preset.ToggleKnob(0);
        preset.IsActive = true;                          // being switched on is not a saved change
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData("Settings", "Ctrl+.", false, "Settings (Ctrl+.)")]
    [InlineData("Settings", "Ctrl+.", true, "Ctrl+.")]
    [InlineData("Home", null, false, "Home")]
    [InlineData("Home", null, true, null)]
    public void ASidebarTooltipSaysOnlyWhatCannotBeReadAlready(string name, string? shortcut, bool expanded, string? expected) =>
        Assert.Equal(expected, SideTip.Instance.Convert(new object[] { name, shortcut!, expanded }, typeof(object), null!, CultureInfo.InvariantCulture));

    [Theory]
    [InlineData(1000, 3, 1000 - 48)]                     // fits: fill the visible width, minus room for the "+"
    [InlineData(500, 7, 7 * 160)]                        // does not fit: 160 px per card, the row scrolls
    public void ColumnsFillOrKeepTheirMinimum(double visible, int cards, double expected)
    {
        object width = new FillOrMinimumWidth().Convert(new object[] { visible, cards, 32.0 }, typeof(double), "160,16", CultureInfo.InvariantCulture);
        Assert.Equal(expected, (double)width);
    }

    // A knob the knob box does not move (the microphone) has no reading to start from: it starts at full volume,
    // keeps a level saved for it, and only such a knob saves a level.
    private static KnobViewModel NewKnob(KnobSettings settings) =>
        new(5, settings, new System.Collections.ObjectModel.ObservableCollection<MavcNg.Core.Knobs.KnobTarget>());

    [Fact]
    public void KnobWithoutKnobBoxStartsAtFullVolume() =>
        Assert.Equal(100, NewKnob(new KnobSettings { UseHardware = false }).Level);

    [Fact]
    public void KnobWithoutKnobBoxKeepsItsSavedLevel() =>
        Assert.Equal(40, NewKnob(new KnobSettings { UseHardware = false, Level = 40 }).Level);

    [Fact]
    public void KnobFollowingTheKnobBoxStartsAtZeroAndSavesNoLevel()
    {
        var settings = new KnobSettings { UseHardware = true };
        KnobViewModel knob = NewKnob(settings);
        Assert.Equal(0, knob.Level);
        knob.ApplyTo(settings);
        Assert.Null(settings.Level);
    }

    [Fact]
    public void OldConfigFilesStillLoadAndEveryKnobStaysOnTheOverlay()
    {
        // A config written by an older version: no showInOverlay or holdLevel, and the removed microphoneLock.
        const string old = """{ "knobCount": 2, "microphoneLock": true, "knobs": [ { "reverse": true }, { "useHardware": false, "level": 100 } ] }""";
        AppConfig config = AppConfig.FromJson(old);
        Assert.All(config.Knobs, k => Assert.True(k.ShowInOverlay));
        Assert.True(config.Knobs[0].Reverse);
        Assert.False(config.Knobs[1].UseHardware);
        Assert.False(config.Knobs[1].HoldLevel);
    }

    [Theory]
    [InlineData("#ff8800", "#FF8800")]
    [InlineData("ff8800", "#FF8800")]
    [InlineData("f80", "#FF8800")]
    [InlineData("  #00AAff ", "#00AAFF")]
    [InlineData("green", null)]
    [InlineData("#12345", null)]
    [InlineData("", null)]
    public void CustomColoursAreReadFromHexText(string text, string? expected)
    {
        Assert.Equal(expected, HouseStyle.Themes.ThemePalettes.NormalHex(text));
    }

    [Fact]
    public void OldConfigFilesGetTheDefaultCustomColourAndFont()
    {
        AppConfig config = AppConfig.FromJson("""{ "accent": "violet" }""");
        Assert.Equal("violet", config.Accent);
        Assert.Equal("", config.FontFamily);
        Assert.NotNull(HouseStyle.Themes.ThemePalettes.NormalHex(config.AccentCustom));
    }

    [Fact]
    public void OldConfigFilesKeepTheOverlayLookAndLeaveTheNumberToTheName()
    {
        AppConfig config = AppConfig.FromJson("""{ "overlayName": false, "overlayBackground": true }""");
        Assert.Null(config.OverlayIndex);   // the view-model then follows OverlayName, as older versions drew it
        Assert.Equal("#FFFFFF", config.OverlayTextColor);
        Assert.Equal("#202020", config.OverlayBackgroundColor);
        Assert.Equal("", config.OverlayBarColor);   // empty: the level follows the accent
        Assert.Equal("text", config.OverlayHalo);
        Assert.Equal(6, config.OverlayHaloSize);
    }

    [Fact]
    public void OverlayColoursAndHaloAreSavedAndRead()
    {
        var config = new AppConfig { OverlayIndex = false, OverlayTextColor = "#AABBCC", OverlayBarColor = "#112233", OverlayHalo = "all", OverlayHaloSize = 12 };
        AppConfig back = AppConfig.FromJson(config.ToJson());
        Assert.False(back.OverlayIndex);
        Assert.Equal("#AABBCC", back.OverlayTextColor);
        Assert.Equal("#112233", back.OverlayBarColor);
        Assert.Equal("all", back.OverlayHalo);
        Assert.Equal(12, back.OverlayHaloSize);
    }

    [Fact]
    public void LeavingAKnobOutOfTheOverlayIsSaved()
    {
        var settings = new KnobSettings();
        KnobViewModel knob = NewKnob(settings);
        Assert.True(knob.ShowInOverlay);
        knob.ShowInOverlay = false;
        knob.ApplyTo(settings);
        Assert.False(settings.ShowInOverlay);
        Assert.False(NewKnob(settings).ShowInOverlay);
    }

    [Fact]
    public void KeepAtLevelIsOffUnlessSwitchedOnAndIsSaved()
    {
        var settings = new KnobSettings();
        KnobViewModel knob = NewKnob(settings);
        Assert.False(knob.HoldLevel);
        knob.HoldLevel = true;
        knob.ApplyTo(settings);
        Assert.True(settings.HoldLevel);
        Assert.True(NewKnob(settings).HoldLevel);
    }

    [Fact]
    public void LevelOfKnobWithoutKnobBoxIsSaved()
    {
        var settings = new KnobSettings { UseHardware = false };
        KnobViewModel knob = NewKnob(settings);
        knob.Level = 70;
        knob.ApplyTo(settings);
        Assert.Equal(70, settings.Level);
    }

    // A fast turn queues many readings; only the newest per knob (and per kind) is applied, in arrival order,
    // so the volume and the overlay never trail behind the knob.
    [Fact]
    public void OnlyTheNewestReadingPerKnobIsApplied()
    {
        var batch = new[]
        {
            new MainViewModel.Work(0, 10, true), new MainViewModel.Work(1, 50, true), new MainViewModel.Work(0, 20, true),
            new MainViewModel.Work(0, 70, false), new MainViewModel.Work(0, 30, true),
        };
        Assert.Equal(new[]
        {
            new MainViewModel.Work(1, 50, true), new MainViewModel.Work(0, 70, false), new MainViewModel.Work(0, 30, true),
        }, MainViewModel.Newest(batch));
    }

    [Fact]
    public void RunningAppsComeFirstInTheTargetList()
    {
        var before = AppPresence.Running;
        try
        {
            AppPresence.Running = new(StringComparer.OrdinalIgnoreCase) { "Discord" };
            var groups = TargetButton.Grouped(new[] { KnobTarget.ForApplication("Aaa"), KnobTarget.ForApplication("Discord"), KnobTarget.Master });
            Assert.Equal(new[] { "Running apps", "Output", "Apps not running" }, groups.Select(g => g.Label));
            Assert.Equal(KnobTarget.ForApplication("Discord"), Assert.Single(groups[0].Targets));
        }
        finally { AppPresence.Running = before; }
    }
}
