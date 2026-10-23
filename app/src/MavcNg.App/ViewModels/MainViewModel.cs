using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using System.Windows.Input;
using System.Windows.Threading;
using MavcNg.App.Helpers;
using MavcNg.App.Services;
using MavcNg.App.Themes;
using MavcNg.Audio;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using MavcNg.Core.Protocol;

namespace MavcNg.App.ViewModels;

/// <summary>One app in the settings list, with a switch for whether it is shown in the target lists.</summary>
public sealed class AppEntry : INotifyPropertyChanged
{
    private readonly Action<string, bool> _onChange;
    private bool _visible;

    public AppEntry(string name, bool visible, Action<string, bool> onChange)
    {
        Name = name;
        _visible = visible;
        _onChange = onChange;
    }

    public string Name { get; }

    public bool Visible
    {
        get => _visible;
        set
        {
            if (value == _visible) return;
            _visible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Visible)));
            _onChange(Name, value);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>A value with a readable label, for dropdowns.</summary>
public sealed record Choice(string Name, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Connects everything: serial frames and slider moves go into one queue, a single worker applies them
/// to the audio mixer, and the UI state is updated on the dispatcher thread.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly string _configPath;
    private readonly AudioMixer _mixer = new();
    private readonly SerialService _serial;
    private readonly Channel<Work> _work = Channel.CreateUnbounded<Work>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _cts = new();
    private AppConfig _config;
    private string _savedJson;
    private HiddenApps _hidden;
    private string _statusText = "Starting...";
    private bool _dirty;
    private bool _connected;
    private readonly HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);
    private volatile IReadOnlySet<string> _claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private volatile bool ReverseKnobOrderRuntime;
    private bool _reverseKnobOrder;
    private bool _showOverlay = true;
    private string _overlayStyle = "dial";
    private string _overlayCorner = "BottomRight";
    private double _overlayHide = 1.5;
    private bool _settingsOpen;
    private bool _ovNeedle = true;
    private bool _ovNumber = true;
    private bool _ovIndicator = true;
    private bool _ovClickable;
    private bool _ovBackground = true;
    private string _ovSize = "small";
    private double _ovOpacity = 0.6;
    private string _settingsPage = "main";
    private ThemePalettes.Mode _mode = ThemePalettes.FollowSystem;
    private ThemePalettes.Accent _accent = ThemePalettes.Green;

    public MainViewModel(Dispatcher dispatcher, string? configPath = null)
    {
        _dispatcher = dispatcher;
        _configPath = configPath ?? AppConfig.DefaultPath;
        _config = AppConfig.Load(_configPath, out string? error);
        _savedJson = _config.ToJson();
        _hidden = new HiddenApps(_config.HiddenApps);
        foreach (string known in _config.KnownApps) _known.Add(known);

        _mode = ThemePalettes.ModeByName(_config.Theme);
        _accent = ThemePalettes.AccentByName(_config.Accent);
        App.SetTheme(_mode, _accent);
        _reverseKnobOrder = _config.ReverseKnobOrder;
        ReverseKnobOrderRuntime = _reverseKnobOrder;
        _showOverlay = _config.ShowOverlay;
        _overlayStyle = _config.OverlayStyle;
        _overlayCorner = _config.OverlayCorner;
        _overlayHide = _config.OverlayHideSeconds;
        _ovNeedle = _config.OverlayNeedle;
        _ovNumber = _config.OverlayNumber;
        _ovIndicator = _config.OverlayIndicator;
        _ovClickable = _config.OverlayClickable;
        _ovBackground = _config.OverlayBackground;
        _ovSize = _config.OverlaySize;
        _ovOpacity = _config.OverlayOpacity;

        Targets.Add(KnobTarget.None);
        Targets.Add(KnobTarget.Master);
        BuildKnobs();
        RefreshClaimed();

        RefreshAppsCommand = new RelayCommand(() => _ = RefreshAppsAsync());
        SaveCommand = new RelayCommand(Save, () => _dirty);
        RevertCommand = new RelayCommand(Revert, () => _dirty);
        ResetCalibrationCommand = new RelayCommand<KnobViewModel>(k => { k?.ResetCalibration(); MarkDirty(); });
        CalibrateCommand = new RelayCommand<KnobViewModel>(k => { if (k is not null) CalibrationRequested?.Invoke(this, k); });
        UnhideAppCommand = new RelayCommand<string>(UnhideApp);
        HideTargetCommand = new RelayCommand<KnobTarget>(HideTarget);
        CheckUpdatesCommand = new RelayCommand(() => _ = CheckUpdatesAsync());

        _serial = new SerialService(_config.SerialPort, _config.BaudRate);
        _serial.FrameReceived += frame => _work.Writer.TryWrite(new Work(frame.KnobIndex, frame.Value, FromHardware: true));
        _serial.StatusChanged += (status, connected) => Post(() =>
        {
            StatusText = status;
            Connected = connected;
        });

        _ = Task.Run(ProcessAsync);
        _serial.Start();
        _ = RefreshAppsAsync();

        StatusText = string.IsNullOrEmpty(error)
            ? "Starting..."
            : $"Config could not be read and was moved aside ({error})";
    }

    /// <summary>Raised on the UI thread with the knob index and its level, for the on-screen overlay.</summary>
    public event EventHandler<(int Knob, int Level)>? LevelShown;

    /// <summary>Raised when a knob's calibrate button is pressed. The window opens the calibration tool.</summary>
    public event EventHandler<KnobViewModel>? CalibrationRequested;

    public ObservableCollection<KnobViewModel> Knobs { get; } = new();

    /// <summary>One shared list for every target dropdown.</summary>
    public ObservableCollection<KnobTarget> Targets { get; } = new();

    public ObservableCollection<string> HiddenNames { get; } = new();

    /// <summary>The colour themes to choose from.</summary>
    public IReadOnlyList<ThemePalettes.Mode> ModeOptions => ThemePalettes.Modes;

    /// <summary>The accent presets, shown as colour swatches.</summary>
    public IReadOnlyList<ThemePalettes.Accent> AccentOptions => ThemePalettes.Accents;

    public ICommand RefreshAppsCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand RevertCommand { get; }

    public ICommand CalibrateCommand { get; }

    public ICommand ResetCalibrationCommand { get; }

    public ICommand UnhideAppCommand { get; }

    public ICommand HideTargetCommand { get; }

    public ICommand CheckUpdatesCommand { get; }

    /// <summary>Asks GitHub for the newest release and reports it in the status line. Nothing is installed.</summary>
    private async Task CheckUpdatesAsync()
    {
        StatusText = "Checking for updates...";
        var version = typeof(MainViewModel).Assembly.GetName().Version ?? new Version(0, 0);
        var result = await Services.UpdateChecker.CheckAsync(version);
        Post(() => StatusText = result.Available && !string.IsNullOrEmpty(Services.UpdateChecker.ReleasesPage)
            ? $"{result.Message} See {Services.UpdateChecker.ReleasesPage}"
            : result.Message);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value, nameof(StatusText));
    }

    public bool Connected
    {
        get => _connected;
        private set => SetField(ref _connected, value, nameof(Connected), nameof(ConnectionText));
    }

    public string ConnectionText => Connected ? "Connected" : "Not connected";

    public bool Dirty
    {
        get => _dirty;
        private set => SetField(ref _dirty, value, nameof(Dirty), nameof(DirtyText));
    }

    public string DirtyText => Dirty ? "Unsaved changes" : "All changes saved";

    public string PortText => $"{_config.SerialPort} @ {_config.BaudRate}";

    /// <summary>Maps knob 1 to the last knob, for hardware wired the other way round.</summary>
    public bool ReverseKnobOrder
    {
        get => _reverseKnobOrder;
        set
        {
            if (value == _reverseKnobOrder) return;
            _reverseKnobOrder = value;
            ReverseKnobOrderRuntime = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ReverseKnobOrder)));
            MarkDirty();
        }
    }

    public IReadOnlyList<Choice> OverlayStyles { get; } = new[]
    {
        new Choice("dial", "Dial with number"),
        new Choice("ring", "Open ring"),
        new Choice("bar", "Bar"),
        new Choice("percent", "Percentage"),
        new Choice("both", "Percentage and bar"),
    };

    public IReadOnlyList<Choice> OverlayCorners { get; } = new[]
    {
        new Choice("TopLeft", "Top left"),
        new Choice("TopRight", "Top right"),
        new Choice("BottomLeft", "Bottom left"),
        new Choice("BottomRight", "Bottom right"),
    };

    public string OverlayStyle
    {
        get => _overlayStyle;
        set { if (value == _overlayStyle) return; _overlayStyle = value; Changed(nameof(OverlayStyle)); MarkDirty(); }
    }

    public string OverlayCorner
    {
        get => _overlayCorner;
        set { if (value == _overlayCorner) return; _overlayCorner = value; Changed(nameof(OverlayCorner)); MarkDirty(); }
    }

    public double OverlayHideSeconds
    {
        get => _overlayHide;
        set { if (Math.Abs(value - _overlayHide) < 0.01) return; _overlayHide = value; Changed(nameof(OverlayHideSeconds)); MarkDirty(); }
    }

    public bool OverlayNeedle { get => _ovNeedle; set { if (value == _ovNeedle) return; _ovNeedle = value; Changed(nameof(OverlayNeedle)); MarkDirty(); } }

    public bool OverlayNumber { get => _ovNumber; set { if (value == _ovNumber) return; _ovNumber = value; Changed(nameof(OverlayNumber)); MarkDirty(); } }

    public bool OverlayClickable { get => _ovClickable; set { if (value == _ovClickable) return; _ovClickable = value; Changed(nameof(OverlayClickable)); MarkDirty(); } }

    public bool OverlayIndicator { get => _ovIndicator; set { if (value == _ovIndicator) return; _ovIndicator = value; Changed(nameof(OverlayIndicator)); MarkDirty(); } }

    public bool OverlayBackground { get => _ovBackground; set { if (value == _ovBackground) return; _ovBackground = value; Changed(nameof(OverlayBackground)); MarkDirty(); } }

    public string OverlaySize { get => _ovSize; set { if (value == _ovSize) return; _ovSize = value; Changed(nameof(OverlaySize)); MarkDirty(); } }

    /// <summary>Opacity of the overlay's dark background.</summary>
    public double OverlayOpacity { get => _ovOpacity; set { if (Math.Abs(value - _ovOpacity) < 0.01) return; _ovOpacity = value; Changed(nameof(OverlayOpacity)); MarkDirty(); } }

    public IReadOnlyList<Choice> OverlaySizes { get; } = new[]
    {
        new Choice("small", "Small"),
        new Choice("medium", "Medium"),
        new Choice("large", "Large"),
    };

    /// <summary>Which page the settings drawer shows: "main" or "overlay". Opening a page slides it in from the drawer.</summary>
    public string SettingsPage
    {
        get => _settingsPage;
        set { if (value == _settingsPage) return; _settingsPage = value; Changed(nameof(SettingsPage)); }
    }

    /// <summary>The app picked in the settings dropdown. Its switch decides whether it appears in the target lists.</summary>
    private AppEntry? _selectedApp;

    public AppEntry? SelectedAppEntry
    {
        get => _selectedApp;
        set { if (ReferenceEquals(value, _selectedApp)) return; _selectedApp = value; Changed(nameof(SelectedAppEntry)); }
    }

    /// <summary>Adds an app by name, so it can be set up before it has ever played sound.</summary>
    public void AddKnownApp(string name)
    {
        string n = name.Trim();
        if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n[..^4];
        if (n.Length == 0 || _known.Contains(n)) return;
        _known.Add(n);
        MarkDirty();
        RebuildTargets(Array.Empty<string>());
        SelectedAppEntry = AppEntries.FirstOrDefault(a => string.Equals(a.Name, n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Opens the calibration tool from the settings, on the first knob.</summary>
    public void OpenCalibrationFromSettings()
    {
        if (Knobs.Count > 0) CalibrationRequested?.Invoke(this, Knobs[0]);
    }

    /// <summary>One row per app: the switch decides whether it appears in the target lists.</summary>
    public ObservableCollection<AppEntry> AppEntries { get; } = new();

    /// <summary>Whether the settings drawer is open. It is not a setting, so it never marks changes.</summary>
    public bool SettingsOpen
    {
        get => _settingsOpen;
        set { if (value == _settingsOpen) return; _settingsOpen = value; Changed(nameof(SettingsOpen)); }
    }

    /// <summary>Unhides the given names (for example the selected entries of the hidden list).</summary>
    public void UnhideNames(IEnumerable<string> names)
    {
        bool any = false;
        foreach (string n in names.ToList())
            any |= _hidden.Remove(n);
        if (any)
        {
            MarkDirty();
            _ = RefreshAppsAsync();
        }
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Shows the knob level on screen for a moment after each change.</summary>
    public bool ShowOverlay
    {
        get => _showOverlay;
        set
        {
            if (value == _showOverlay) return;
            _showOverlay = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowOverlay)));
            MarkDirty();
        }
    }

    /// <summary>Follow Windows, dark or light. Changing it recolours the window and switches the icon at once.</summary>
    public ThemePalettes.Mode SelectedMode
    {
        get => _mode;
        set
        {
            if (value is null || value == _mode) return;
            _mode = value;
            App.SetTheme(_mode, _accent);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedMode)));
            MarkDirty();
        }
    }

    /// <summary>The accent colour. It changes the knob arcs in the window and in the icon.</summary>
    public ThemePalettes.Accent SelectedAccent
    {
        get => _accent;
        set
        {
            if (value is null || value == _accent) return;
            _accent = value;
            App.SetTheme(_mode, _accent);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedAccent)));
            MarkDirty();
        }
    }

    private void BuildKnobs()
    {
        _suppressDirty++;
        try { BuildKnobsCore(); }
        finally { _suppressDirty--; }
    }

    private void BuildKnobsCore()
    {
        Knobs.Clear();
        for (int i = 0; i < _config.Knobs.Count; i++)
        {
            var knob = new KnobViewModel(i, _config.Knobs[i], Targets);
            // Live readings are not edits: only the settings count as unsaved changes.
            knob.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(KnobViewModel.Raw) or nameof(KnobViewModel.RawText) or nameof(KnobViewModel.HardwareText)
                    or nameof(KnobViewModel.Level) or nameof(KnobViewModel.LevelText)) return;
                MarkDirty();
            };
            knob.LevelChangedByUser += (_, level) => _work.Writer.TryWrite(new Work(knob.Index, level, FromHardware: false));
            Knobs.Add(knob);
        }
    }

    /// <summary>A pending change: a physical frame (value is the raw reading) or a slider move (value is the level).</summary>
    private readonly record struct Work(int KnobIndex, int Value, bool FromHardware);

    /// <summary>Applies queued changes to the mixer. Runs on a background thread.</summary>
    private async Task ProcessAsync()
    {
        await foreach (Work item in _work.Reader.ReadAllAsync(_cts.Token))
        {
            if (item.KnobIndex >= Knobs.Count)
                continue;

            int index = item.FromHardware && ReverseKnobOrderRuntime ? Knobs.Count - 1 - item.KnobIndex : item.KnobIndex;
            KnobViewModel knob = Knobs[index];
            int level = item.Value;

            if (item.FromHardware)
            {
                int raw = item.Value;
                Post(() => knob.SetPhysical(raw));
                level = knob.Calibration.Apply(raw);
                int shown = level;
                Post(() => LevelShown?.Invoke(this, (knob.Index, shown)));
            }

            float volume = KnobMath.ToVolume(level, knob.Reverse);
            try
            {
                // A knob can control several targets: every one of them follows the knob.
                foreach (KnobTarget target in knob.Chosen.ToList())
                {
                    int changed = _mixer.Apply(target, volume, _claimed);
                    if (changed == 0)
                        Services.MixerLog.Throttled($"nochange{knob.Index}{target}",
                            $"knob {knob.Index + 1}: '{target}' has no audio session to change right now",
                            TimeSpan.FromSeconds(5));
                }
            }
            catch (Exception ex)
            {
                Services.MixerLog.Throttled($"err{knob.Index}", $"knob {knob.Index + 1}: audio error {ex}", TimeSpan.FromSeconds(5));
                Post(() => StatusText = $"Audio error: {ex.Message}");
            }
        }
    }

    private async Task RefreshAppsAsync()
    {
        IReadOnlyList<string> apps = await Task.Run(() =>
        {
            try { return _mixer.ListApplications(); }
            catch (Exception) { return Array.Empty<string>(); }
        });

        Post(() => RebuildTargets(apps));
    }

    private void RebuildTargets(IReadOnlyList<string> apps)
    {
        _suppressDirty++;
        try { RebuildTargetsCore(apps); }
        finally { _suppressDirty--; }
    }

    private void RebuildTargetsCore(IReadOnlyList<string> apps)
    {
        // Keep saved targets visible even when their app is not running right now.
        var needed = Knobs.SelectMany(k => k.Chosen)
            .Where(t => t.Kind == TargetKind.Application)
            .Select(t => t.Name);

        foreach (string a in apps) _known.Add(a);
        var names = apps.Concat(needed).Concat(_known)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase);

        var list = new List<KnobTarget> { KnobTarget.None, KnobTarget.Master, KnobTarget.Focused, KnobTarget.OtherApps };
        list.AddRange(names.Select(KnobTarget.ForApplication));

        // Update in place, so existing ComboBox selections keep working.
        for (int i = Targets.Count - 1; i >= 0; i--)
            if (!list.Contains(Targets[i]))
                Targets.RemoveAt(i);
        for (int i = 0; i < list.Count; i++)
        {
            if (i < Targets.Count && Targets[i] == list[i]) continue;
            if (!Targets.Contains(list[i])) Targets.Insert(i, list[i]);
        }

        RebuildHiddenList();
    }

    private void RebuildHiddenList()
    {
        HiddenNames.Clear();
        foreach (string n in _hidden.Names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            HiddenNames.Add(n);

        var all = _known.Concat(Knobs.SelectMany(k => k.Chosen)
                .Where(t => t.Kind == TargetKind.Application).Select(t => t.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        AppEntries.Clear();
        foreach (string name in all)
            AppEntries.Add(new AppEntry(name, !_hidden.Contains(name), OnAppVisibilityChanged));
    }

    /// <summary>The switch in the settings: on means the app is listed, off means it is hidden everywhere.</summary>
    private void OnAppVisibilityChanged(string name, bool visible)
    {
        if (visible) _hidden.Remove(name);
        else _hidden.Add(name);
        MarkDirty();
        RebuildTargets(Array.Empty<string>());
    }

    /// <summary>Hides a target. Called by the button next to each target dropdown.</summary>
    public void HideTarget(KnobTarget? target)
    {
        if (target is null || target.Kind != TargetKind.Application) return;
        if (_hidden.Add(target.Name))
        {
            MarkDirty();
            RebuildTargets(Array.Empty<string>());
            StatusText = $"Hidden: {target.Name}";
        }
    }

    private void UnhideApp(string? name)
    {
        if (name is null) return;
        if (_hidden.Remove(name))
        {
            MarkDirty();
            _ = RefreshAppsAsync();
        }
    }

    /// <summary>Adds a name typed by the user to the hidden list.</summary>
    public void AddHidden(string name)
    {
        if (_hidden.Add(name))
        {
            MarkDirty();
            RebuildTargets(Array.Empty<string>());
        }
    }

    /// <summary>The app names that have their own knob. Other apps skips these.</summary>
    private void RefreshClaimed()
    {
        // Other apps leaves alone: apps with their own knob, and apps on the ignore list.
        _claimed = Knobs.SelectMany(k => k.Chosen)
            .Where(t => t.Kind == TargetKind.Application)
            .Select(t => t.Name)
            .Concat(_hidden.Names)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>While the lists are rebuilt or the knobs are loaded, the UI changes things by itself. Those are not user edits.</summary>
    private int _suppressDirty;

    private void MarkDirty()
    {
        if (_suppressDirty > 0) return;
        RefreshClaimed();
        Dirty = true;
        CommandManager.InvalidateRequerySuggested();
    }

    private void Save()
    {
        for (int i = 0; i < Knobs.Count && i < _config.Knobs.Count; i++)
            Knobs[i].ApplyTo(_config.Knobs[i]);
        _config.HiddenApps = _hidden.Names.ToList();
        _config.KnownApps = _known.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        _config.ReverseKnobOrder = _reverseKnobOrder;
        _config.ShowOverlay = _showOverlay;
        _config.OverlayStyle = _overlayStyle;
        _config.OverlayCorner = _overlayCorner;
        _config.OverlayHideSeconds = _overlayHide;
        _config.OverlayNeedle = _ovNeedle;
        _config.OverlayNumber = _ovNumber;
        _config.OverlayIndicator = _ovIndicator;
        _config.OverlayClickable = _ovClickable;
        _config.OverlayBackground = _ovBackground;
        _config.OverlaySize = _ovSize;
        _config.OverlayOpacity = _ovOpacity;
        _config.Theme = _mode.Name;
        _config.Accent = _accent.Name;

        _config.Save(_configPath);
        _savedJson = _config.ToJson();
        Dirty = false;
        CommandManager.InvalidateRequerySuggested();
        StatusText = $"Saved to {_configPath}";
    }

    private void Revert()
    {
        _config = AppConfig.FromJson(_savedJson);
        _hidden = new HiddenApps(_config.HiddenApps);
        _mode = ThemePalettes.ModeByName(_config.Theme);
        _accent = ThemePalettes.AccentByName(_config.Accent);
        App.SetTheme(_mode, _accent);
        _reverseKnobOrder = _config.ReverseKnobOrder;
        ReverseKnobOrderRuntime = _reverseKnobOrder;
        _showOverlay = _config.ShowOverlay;
        _overlayStyle = _config.OverlayStyle;
        _overlayCorner = _config.OverlayCorner;
        _overlayHide = _config.OverlayHideSeconds;
        _ovNeedle = _config.OverlayNeedle;
        _ovNumber = _config.OverlayNumber;
        _ovIndicator = _config.OverlayIndicator;
        _ovClickable = _config.OverlayClickable;
        Changed(nameof(OverlayIndicator));
        _ovBackground = _config.OverlayBackground;
        _ovSize = _config.OverlaySize;
        _ovOpacity = _config.OverlayOpacity;
        Changed(nameof(OverlayOpacity));
        Changed(nameof(OverlayNeedle));
        Changed(nameof(OverlayNumber));
        Changed(nameof(OverlayBackground));
        Changed(nameof(OverlaySize));
        _known.Clear();
        foreach (string known in _config.KnownApps) _known.Add(known);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ReverseKnobOrder)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowOverlay)));
        Changed(nameof(OverlayStyle));
        Changed(nameof(OverlayCorner));
        Changed(nameof(OverlayHideSeconds));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedMode)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedAccent)));
        BuildKnobs();
        RebuildTargets(Array.Empty<string>());
        Dirty = false;
        CommandManager.InvalidateRequerySuggested();
        StatusText = "Changes discarded";
        _ = RefreshAppsAsync();
    }

    private void Post(Action action) => _dispatcher.BeginInvoke(action);

    public void Dispose()
    {
        _cts.Cancel();
        _work.Writer.TryComplete();
        _serial.Dispose();
        _mixer.Dispose();
        _cts.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, params string[] names)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        foreach (string name in names)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
