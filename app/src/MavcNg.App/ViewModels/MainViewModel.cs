using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using System.Windows.Input;
using System.Windows.Threading;
using MavcNg.App.Helpers;
using MavcNg.App.Services;
using AppKit.Themes;
using MavcNg.App.Themes;
using MavcNg.Audio;
using MavcNg.Core;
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

    /// <summary>The settings file this run reads and writes.</summary>
    public string ConfigPath => _configPath;
    private readonly AudioMixer _mixer = new();
    private readonly MicMonitor _monitor = new();
    private SerialService _serial = null!;
    private string _firmwareVersion = "";

    /// <summary>Opens the serial connection on the configured port, replacing any running one.</summary>
    private void StartSerial()
    {
        _serial?.Dispose();
        _firmwareVersion = "";
        _boardPins = Array.Empty<int>();
        _usablePins = Array.Empty<int>();
        _pinsKnown = false;
        _wiring = null;
        WiringChanged();
        Changed(nameof(FirmwareText), nameof(FlashReminder), nameof(PinChoices), nameof(PinRows), nameof(PinsAvailable), nameof(PinsHint));
        _serial = new SerialService(_config.SerialPort, _config.BaudRate);
        _serial.TextReceived += text => { if (_showBoxOutput) _serialLog.Add(text); };
        _serial.FrameReceived += frame => _work.Writer.TryWrite(new Work(frame.KnobIndex, frame.Value, FromHardware: true));
        _serial.StatusChanged += (status, connected) => Post(() =>
        {
            StatusText = status;
            Connected = connected;
            ConnectionDetail = status;
            WiringChanged();
        });
        _serial.WiringReceived += wiring => Post(() =>
        {
            _wiring = wiring;
            WiringChanged();
        });
        _serial.VersionReceived += version => Post(() =>
        {
            _firmwareVersion = version;
            Changed(nameof(FirmwareText), nameof(FlashReminder));
        });
        _serial.PinsReceived += pins => Post(() =>
        {
            _boardPins = pins.ToArray();
            _pinsKnown = true;
            Changed(nameof(PinRows), nameof(PinsAvailable), nameof(PinsHint));
            _serial.ScanPins(true);   // one live reading tells which pins this box can use
        });
        _monitor.LevelsChanged += () => Post(() => MicLevelsChanged?.Invoke());
        _monitor.StoppedByItself += why => Post(() =>
        {
            StatusText = why;
            RefreshMicListening();
            MicLevelsChanged?.Invoke();
        });
        _serial.PinReadingsReceived += readings => Post(() =>
        {
            TakeUsablePins(readings.Select(r => r.Pin).ToArray());
            DateTime now = DateTime.UtcNow;
            foreach ((int pin, int value) in readings)
            {
                _pinReadings[pin] = value;
                // A pin is "moving" when its reading covered a real range in the last moment: a knob being turned on it
                // sweeps through many percent, a floating pin only wanders by one or two.
                if (!_pinHistory.TryGetValue(pin, out var history)) _pinHistory[pin] = history = new List<(DateTime, int)>();
                history.Add((now, value));
                history.RemoveAll(h => now - h.Item1 > PinMovingWindow);
                if (history.Max(h => h.Item2) - history.Min(h => h.Item2) >= PinMovingRange) _pinMoved[pin] = now;
            }
            PinReadingsChanged?.Invoke();
        });
        _serial.Start();
    }

    // ---------------------------------------------------------------- debug view

    private readonly SerialLog _serialLog = new();
    private DispatcherTimer? _serialLogTimer;
    private volatile bool _showBoxOutput;

    /// <summary>Shows what the knob box sends. For finding faults; not saved, so it is off again at the next start.</summary>
    public bool ShowBoxOutput
    {
        get => _showBoxOutput;
        set
        {
            if (value == _showBoxOutput) return;
            _serialLog.Clear();
            _showBoxOutput = value;
            if (value)
            {
                // The box sends a lot while a knob turns, so the text is refreshed a few times a second, not per message.
                _serialLogTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background,
                    (_, _) => { if (_serialLog.TakeChanged()) Changed(nameof(BoxOutput)); }, _dispatcher);
                _serialLogTimer.Start();
                _serial.RequestPositions();   // something to see straight away, also while no knob moves
            }
            else _serialLogTimer?.Stop();
            Changed(nameof(ShowBoxOutput), nameof(BoxOutput));
        }
    }

    public string BoxOutput => _serialLog.Text;

    // ---------------------------------------------------------------- updates

    private bool _checkUpdates = true;
    private ReleaseInfo? _release;
    private bool _updateAvailable;
    private bool _updateBusy;
    private string _updateStatus = "Not checked yet.";

    /// <summary>Look for a newer release when MAVC-NG starts (a setting; nothing is installed without a click).</summary>
    public bool CheckForUpdates { get => _checkUpdates; set { if (value == _checkUpdates) return; _checkUpdates = value; Changed(nameof(CheckForUpdates)); MarkDirty(); } }

    /// <summary>Which releases are offered as updates.</summary>
    public sealed record UpdateChannel(bool Previews, string DisplayName);

    public IReadOnlyList<UpdateChannel> UpdateChannels { get; } = [new(false, "Stable"), new(true, "Preview")];

    private bool _previewUpdates;

    /// <summary>Stable releases only, or previews too. A change looks for an update straight away.</summary>
    public UpdateChannel SelectedUpdateChannel
    {
        get => UpdateChannels.First(channel => channel.Previews == _previewUpdates);
        set
        {
            if (value is null || value.Previews == _previewUpdates) return;
            _previewUpdates = value.Previews;
            Changed(nameof(SelectedUpdateChannel));
            MarkDirty();
            _ = CheckForUpdatesAsync(quiet: false);
        }
    }

    /// <summary>What the last check found, or what the download is doing.</summary>
    public string UpdateStatus { get => _updateStatus; private set => SetField(ref _updateStatus, value, nameof(UpdateStatus)); }

    /// <summary>True when GitHub has a newer release. Shows the dot on the Settings button and the update button.</summary>
    public bool UpdateAvailable { get => _updateAvailable; private set => SetField(ref _updateAvailable, value, nameof(UpdateAvailable)); }

    public bool UpdateBusy { get => _updateBusy; private set => SetField(ref _updateBusy, value, nameof(UpdateBusy), nameof(UpdateIdle)); }

    public bool UpdateIdle => !_updateBusy;

    /// <summary>Off only while an update is being installed. During a check the button spins instead of turning grey.</summary>
    public bool CanCheckUpdates { get => _canCheckUpdates; private set => SetField(ref _canCheckUpdates, value, nameof(CanCheckUpdates)); }
    private bool _canCheckUpdates = true;

    /// <summary>The page of the newer release, for "What's new".</summary>
    public string? ReleasePage => _release?.PageUrl;

    /// <summary>Asks GitHub for the latest release. A quiet check (at start) says nothing when it fails.</summary>
    public async Task CheckForUpdatesAsync(bool quiet)
    {
        if (UpdateBusy) return;
        if (App.IsDev)
        {
            // A build from the project folder is always "behind" the last release, and it must never replace itself.
            UpdateAvailable = false;
            UpdateStatus = "This is a development copy, so updates are off.";
            return;
        }
        UpdateBusy = true;
        if (!quiet) UpdateStatus = "Checking…";
        try
        {
            UpdateResult result;
            bool previews;
            do
            {
                previews = _previewUpdates;
                result = await UpdateChecker.CheckAsync(AppVersion.Number, previews);
            } while (previews != _previewUpdates);   // changed meanwhile: that answer is for the other choice
            _release = result.Release;
            UpdateAvailable = result.Available;
            Changed(nameof(ReleasePage));
            // A quiet check that failed says nothing: being offline at the start is not worth a message.
            if (!quiet || result.Release is not null)
                UpdateStatus = result.Release is null || result.Available ? result.Message : $"{result.Message} Checked at {DateTime.Now:t}.";
        }
        finally
        {
            UpdateBusy = false;
        }
    }

    /// <summary>Downloads the newer release, checks it, then closes MAVC-NG; a script swaps the files and starts the new version.</summary>
    public async Task InstallUpdateAsync()
    {
        if (_release is null || UpdateBusy) return;
        if (Dirty) { UpdateStatus = "Save or discard your changes first, then install the update."; return; }
        if (!UpdateInstaller.CanInstallHere(out string reason)) { UpdateStatus = reason; return; }
        UpdateBusy = true;
        CanCheckUpdates = false;
        UpdateStatus = "Downloading…";
        try
        {
            var progress = new Progress<int>(percent => UpdateStatus = $"Downloading… {percent}%");
            string files = await UpdateInstaller.DownloadAsync(_release, AppVersion.Number, progress, CancellationToken.None);
            // Something may have been changed during the download, and quitting for the update does not ask.
            if (Dirty) { UpdateStatus = "Save or discard your changes first, then install the update."; return; }
            UpdateStatus = "Installing and restarting…";
            UpdateInstaller.StartSwap(files);
            App.ExitForUpdate();
        }
        catch (UpdateException ex)
        {
            UpdateStatus = ex.Message;
        }
        finally
        {
            CanCheckUpdates = true;
            UpdateBusy = false;
        }
    }

    /// <summary>Back to the saved choice. An update that was found for the other choice is looked up again.</summary>
    private void RevertUpdateChannel()
    {
        if (_previewUpdates == _config.PreviewUpdates) return;
        _previewUpdates = _config.PreviewUpdates;
        Changed(nameof(SelectedUpdateChannel));
        _ = CheckForUpdatesAsync(quiet: false);
    }

    // ---------------------------------------------------------------- wiring

    private BoardWiring? _wiring;

    private void WiringChanged() =>
        Changed(nameof(WiringChoices), nameof(WiringChoice), nameof(WiringAvailable), nameof(WiringHint), nameof(WiringWarning));

    /// <summary>The ways a knob box can be wired. The knob box says which ones its firmware knows.</summary>
    public IReadOnlyList<Choice> WiringChoices =>
        _wiring is null ? Array.Empty<Choice>() : _wiring.Names.Select((name, i) => new Choice(i.ToString(), name)).ToList();

    /// <summary>The wiring in use. The knob box stores a new choice and answers with it.</summary>
    public string WiringChoice
    {
        get => _wiring?.Used.ToString() ?? "";
        set
        {
            if (!WiringAvailable || value == WiringChoice || !int.TryParse(value, out int wiring)) return;
            _serial.SendWiring(wiring);
        }
    }

    public bool WiringAvailable => Connected && _wiring is not null;

    public string WiringHint =>
        !Connected ? "Connect the knob box to choose its wiring."
        : _wiring is null ? "This knob box has older firmware. Flash the firmware to choose its wiring."
        : "";

    /// <summary>Said when the chosen wiring is not the one the box seems to have; otherwise empty.</summary>
    public string WiringWarning => WiringAvailable && _wiring!.Mismatch
        ? $"This box looks like it is wired as {_wiring.Names[_wiring.Detected]}. With the wrong choice, its knobs may not work."
        : "";

    // ---------------------------------------------------------------- knob pins

    private readonly Dictionary<int, int> _pinReadings = new();
    private readonly Dictionary<int, DateTime> _pinMoved = new();
    private readonly Dictionary<int, List<(DateTime At, int Value)>> _pinHistory = new();
    private static readonly TimeSpan PinMovingWindow = TimeSpan.FromMilliseconds(1000);
    private const int PinMovingRange = 6;
    private DispatcherTimer? _pinScanTimer;

    /// <summary>Raised when new live readings of the pins have arrived, so an open pin list can show them.</summary>
    public event Action? PinReadingsChanged;

    /// <summary>The live position of a pin as text ("54%"), or empty when there is none yet.</summary>
    public string PinReadingText(int pin) => _pinReadings.TryGetValue(pin, out int value) ? $"{value}%" : "";

    /// <summary>True for a moment after the reading of a pin jumped, which means a knob is being turned on it.</summary>
    public bool PinReadingMoving(int pin) => _pinMoved.TryGetValue(pin, out DateTime at) && DateTime.UtcNow - at < TimeSpan.FromMilliseconds(900);

    /// <summary>The pin list opened: the knob box starts sending the live position of every pin. It is asked again every second.</summary>
    public void BeginPinScan()
    {
        if (!PinsAvailable) return;
        _pinReadings.Clear();
        _pinMoved.Clear();
        _pinHistory.Clear();
        _pinScanSeconds = 0;
        _serial.ScanPins(true);
        _pinScanTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pinScanTimer.Tick -= PinScanTick;
        _pinScanTimer.Tick += PinScanTick;
        _pinScanTimer.Start();
    }

    private int _pinScanSeconds;

    /// <summary>Once a second while a pin list is open: ask for readings again. It ends the scan after a minute, or when the box is gone.</summary>
    private void PinScanTick(object? sender, EventArgs e)
    {
        if (!PinsAvailable || ++_pinScanSeconds > 60) { EndPinScan(); return; }
        _serial.ScanPins(true);
    }

    /// <summary>The pin list closed: the live readings stop.</summary>
    public void EndPinScan()
    {
        _pinScanTimer?.Stop();
        _serial.ScanPins(false);
    }

    private int[] _boardPins = Array.Empty<int>();
    private int[] _usablePins = Array.Empty<int>();
    private bool _pinsKnown;

    /// <summary>The pins a knob can be wired to, for the pin lists. The knob box says which ones: every live reading names them.</summary>
    public IReadOnlyList<Choice> PinChoices => _usablePins.Select(p => new Choice(p.ToString(), PinMap.Label(p))).ToList();

    /// <summary>Keeps the pins the box reports. A scan that was only started to learn them stops again.</summary>
    private void TakeUsablePins(int[] pins)
    {
        if (_pinScanTimer is not { IsEnabled: true }) _serial.ScanPins(false);
        if (pins.SequenceEqual(_usablePins)) return;
        _usablePins = pins;
        Changed(nameof(PinChoices), nameof(PinsAvailable));
    }

    /// <summary>One row per knob, in the order shown, with its pin. The list is built again whenever the pins the knob order or the number of knobs change.</summary>
    public IReadOnlyList<PinRow> PinRows =>
        Enumerable.Range(0, Math.Min(KnobCount, Knobs.Count)).Select(i =>
        {
            int input = PinRow.InputOf(i, Knobs.Count, _reverseKnobOrder);
            return new PinRow(Knobs[i], input, input < _boardPins.Length ? _boardPins[input].ToString() : "", ChoosePin);
        }).ToList();

    /// <summary>True when the knob box is connected and its firmware can change pins (firmware from this version on).</summary>
    public bool PinsAvailable => Connected && _pinsKnown && _usablePins.Length > 0;

    public string PinsHint =>
        !Connected ? "Connect the knob box to choose its pins."
        : !_pinsKnown ? "This knob box has older firmware. Flash the firmware to choose pins."
        : "";

    /// <summary>Gives a knob another pin. A pin another knob uses swaps over to it. The knob box stores the result.</summary>
    private void ChoosePin(int knob, string value)
    {
        if (!PinsAvailable || !int.TryParse(value, out int pin) || knob >= KnobCount) return;
        int[] map = PinMap.Choose(_boardPins, KnobCount, knob, pin, _usablePins);
        _serial.SendPins(map);
        _boardPins = map;
        Post(() => Changed(nameof(PinRows)));   // after the choice has finished, so the other rows show a swap
    }

    /// <summary>Puts the pins back to the standard knob box's.</summary>
    public void ResetPins()
    {
        if (!PinsAvailable) return;
        _boardPins = PinMap.ForCount(KnobCount, _usablePins);
        _serial.SendPins(_boardPins);
        Changed(nameof(PinRows));
    }

    // ---------------------------------------------------------------- firmware and USB driver

    private bool _deviceBusy;
    private string _deviceStatus = "";
    private double _flashFraction;

    /// <summary>True while flashing or installing the driver. The buttons wait meanwhile.</summary>
    public bool DeviceBusy
    {
        get => _deviceBusy;
        private set { _deviceBusy = value; Changed(nameof(DeviceBusy), nameof(DeviceIdle)); }
    }

    public bool DeviceIdle => !_deviceBusy;

    /// <summary>What flashing or the driver install is doing, or how it ended.</summary>
    public string DeviceStatus
    {
        get => _deviceStatus;
        private set { _deviceStatus = value; Changed(nameof(DeviceStatus)); }
    }

    /// <summary>How much of the firmware is written, 0..1. Drives the progress bar.</summary>
    public double FlashFraction
    {
        get => _flashFraction;
        private set { _flashFraction = value; Changed(nameof(FlashFraction)); }
    }

    private bool _flashing;

    /// <summary>Shows the progress bar only while writing.</summary>
    public bool Flashing
    {
        get => _flashing;
        private set { _flashing = value; Changed(nameof(Flashing)); }
    }

    public string DriverText
    {
        get
        {
            string? version = DeviceTools.InstalledDriverVersion();
            string board = DeviceTools.IsCp2102Present() ? " A knob box with a CP2102 chip is plugged in." : "";
            return version is null
                ? "No CP2102 driver found. Install it when Windows shows no COM port for the knob box." + board
                : $"CP2102 driver {version} is installed.{board}";
        }
    }

    public string DriverButtonText => DeviceTools.IsDriverInstalled() ? "Reinstall CP2102 driver" : "Install CP2102 driver";

    /// <summary>
    /// The port to flash: the board's current connection, else the chosen port, else the only COM port there is.
    /// Null when that is unclear; then the user picks the port above.
    /// </summary>
    public string? FlashPort()
    {
        if (_serial.ConnectedPort is { } connected) return connected;
        if (_config.SerialPort != SerialService.AutoPort) return _config.SerialPort;
        var ports = SerialService.AvailablePorts();
        return ports.Count == 1 ? ports[0] : null;
    }

    /// <summary>Writes the bundled firmware. The app's own connection lets go of the port meanwhile, then reconnects.</summary>
    public async Task FlashFirmwareAsync(string port)
    {
        DeviceBusy = true;
        Flashing = true;
        FlashFraction = 0;
        _serial.Dispose();
        Connected = false;
        StatusText = $"Flashing the knob box on {port}";
        try
        {
            await DeviceTools.FlashAsync(port, new Progress<string>(s => DeviceStatus = s),
                new Progress<int>(p => FlashFraction = p / 100.0), CancellationToken.None);
            DeviceStatus = "Done. The knob box runs the new firmware.";
        }
        catch (Exception ex)
        {
            DeviceStatus = ex.Message;
        }
        finally
        {
            Flashing = false;
            await Task.Delay(1500);   // the board restarts after writing
            StartSerial();
            DeviceBusy = false;
        }
    }

    /// <summary>Downloads and installs the CP2102 driver. Windows asks for permission.</summary>
    public async Task InstallDriverAsync()
    {
        DeviceBusy = true;
        try
        {
            bool installed = await DeviceTools.InstallDriverAsync(new Progress<string>(s => DeviceStatus = s), CancellationToken.None);
            DeviceStatus = installed
                ? "Driver installed. Unplug the knob box and plug it in again if it does not show up."
                : "Not installed: Windows did not get permission.";
        }
        catch (Exception ex)
        {
            DeviceStatus = ex.Message;
        }
        finally
        {
            DeviceBusy = false;
            Changed(nameof(DriverText), nameof(DriverButtonText));
        }
    }

    /// <summary>The app version, for the Updates section.</summary>
    public string VersionText => AppVersion.Text(App.IsDev);

    /// <summary>
    /// How many knobs the box has. Fewer removes the last cards, more adds new ones. Knobs beyond what the
    /// firmware reads still work from their on-screen slider.
    /// </summary>
    private readonly Stack<KnobSettings> _removedKnobs = new();

    public int KnobCount
    {
        get => _config.KnobCount;
        set
        {
            int count = Math.Clamp(value, 1, AppConfig.MaxKnobCount);
            if (count == _config.KnobCount) return;
            WriteToConfig();   // keep the current knobs' settings before the list changes
            // Removed knobs are kept aside, so lowering the count and raising it again brings their targets back.
            while (_config.Knobs.Count > count)
            {
                _removedKnobs.Push(_config.Knobs[^1]);
                _config.Knobs.RemoveAt(_config.Knobs.Count - 1);
            }
            while (_config.Knobs.Count < count)
                _config.Knobs.Add(_removedKnobs.Count > 0 ? _removedKnobs.Pop() : new KnobSettings());
            _config.KnobCount = count;
            BuildKnobs();
            _serial.RequestPositions();   // new cards pick up their knob's position straight away
            RebuildTargets(Array.Empty<string>());
            Changed(nameof(KnobCount), nameof(CanAddKnob), nameof(PinRows));
            MarkDirty();
        }
    }

    /// <summary>What the firmware reported about itself.</summary>
    public string FirmwareText => _firmwareVersion.Length > 0
        ? $"MAVC-NG firmware, protocol version {_firmwareVersion}{(FirmwareVersion.IsOlder(BoxFirmware, DeviceTools.FirmwareImageVersion) ? $". Version {DeviceTools.FirmwareImageVersion} is ready to flash." : "")}"
        : "Firmware not identified yet";

    private int? BoxFirmware => int.TryParse(_firmwareVersion, out int version) ? version : null;

    /// <summary>True while Home reminds the user to flash: this MAVC-NG came with newer firmware than the connected box has.</summary>
    public bool FlashReminder => Connected && FirmwareVersion.Remind(BoxFirmware, DeviceTools.FirmwareImageVersion, _config.SkippedFirmware);

    /// <summary>No more reminders for the firmware this MAVC-NG came with. A newer one is announced again.</summary>
    public void SkipFirmware()
    {
        SaveViewChoice(c => c.SkippedFirmware = DeviceTools.FirmwareImageVersion ?? 0);
        Changed(nameof(FlashReminder));
    }

    /// <summary>"Automatic" plus every COM port Windows lists right now, each with what device it is.</summary>
    public IReadOnlyList<Choice> PortChoices
    {
        get
        {
            IReadOnlyList<string> ports = SerialService.AvailablePorts();
            IReadOnlyDictionary<string, string> names = SerialService.PortNames();
            var list = new List<Choice> { new Choice(SerialService.AutoPort, "Automatic (find the knob box)") };
            list.AddRange(ports.Select(p => new Choice(p, names.TryGetValue(p, out string? name) ? $"{p}: {name}" : p)));
            if (_config.SerialPort != SerialService.AutoPort && !ports.Contains(_config.SerialPort))
                list.Add(new Choice(_config.SerialPort, $"{_config.SerialPort} (not present)"));
            return list;
        }
    }

    /// <summary>The COM port to use. Applies at once and is saved with the other settings.</summary>
    public string SerialPortChoice
    {
        get => _config.SerialPort;
        set
        {
            if (string.IsNullOrEmpty(value) || value == _config.SerialPort) return;
            _config.SerialPort = value;
            Changed(nameof(SerialPortChoice), nameof(PortText), nameof(PortChoices));
            StartSerial();
            MarkDirty();
        }
    }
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
    private double _overlayX = 100;
    private double _overlayY = 100;
    private double _overlayHide = 1.5;
    private bool _settingsOpen;
    private bool _ovNeedle = true;
    private bool _ovNumber = true;
    private bool _ovName = true;
    private bool _ovShowAll;
    private bool _ovIndicator = true;
    private bool _ovSound = true;
    private bool _ovClickable;
    private int _ovScale = 60;
    private int _uiScale = 100;
    private string _connIndicator = "dot";
    private bool _showSoundLevels = true;
    private bool _ovBackground = true;
    private bool _ovIndex = true;
    private string _ovTextColor = "#FFFFFF";
    private string _ovBackColor = "#202020";
    private string _ovBarColor = "";
    private string _ovHalo = "text";
    private int _ovHaloSize = 6;
    private string _ovHaloColor = "#000000";
    private double _ovOpacity = 0.75;
    private string _settingsPage = "main";
    private ThemePalettes.Mode _mode = ThemePalettes.FollowSystem;
    private ThemePalettes.Accent _accent = ThemePalettes.Green;
    private StyleChoice _style = StyleChoice.Read(null, null);

    public MainViewModel(Dispatcher dispatcher, string? configPath = null)
    {
        _dispatcher = dispatcher;
        _configPath = configPath ?? AppConfig.DefaultPath;
        _config = AppConfig.Load(_configPath, out string? error);
        _savedJson = _config.ToJson();
        _lastState = _savedJson;
        _hidden = new HiddenApps(_config.HiddenApps);
        // One-time updates of the saved config, in order. Each runs once; the file is saved when any ran.
        int startVersion = _config.SystemAppsVersion;
        if (_config.SystemAppsVersion < 2)
        {
            foreach (string system in HiddenApps.SystemDefaults) _hidden.Add(system);
            _config.HiddenApps = _hidden.Names.ToList();
            _config.SystemAppsVersion = 2;
        }
        if (_config.SystemAppsVersion < 3)
        {
            _config.ConnectionIndicator = "dot";
            _config.SystemAppsVersion = 3;
        }
        if (_config.SystemAppsVersion < 4)
        {
            _config.SystemAppsVersion = 4;
        }
        if (_config.SystemAppsVersion < 6)
        {
            // Version 5 briefly turned the overlay background off; the background is the default look again.
            _config.OverlayBackground = true;
            _config.SystemAppsVersion = 6;
        }
        if (_config.SystemAppsVersion < 7)
        {
            // The Windows sounds session has no process; it is now listed as "System sounds".
            _hidden.Remove("Systemsounds");
            _hidden.Remove("audiodg");
            _hidden.Add(MavcNg.Audio.AudioMixer.SystemSoundsName);
            _config.HiddenApps = _hidden.Names.ToList();
            _config.SystemAppsVersion = 7;
        }
        if (_config.SystemAppsVersion < 8)
        {
            _hidden.Add(HiddenApps.NvidiaRecorder);
            _config.HiddenApps = _hidden.Names.ToList();
            _config.SystemAppsVersion = 8;
        }
        if (_config.SystemAppsVersion != startVersion)
        {
            try { _config.Save(_configPath); }
            catch (Exception) { /* the next save writes it */ }
            _savedJson = _config.ToJson();
        }
        foreach (string known in _config.KnownApps) _known.Add(known);
        AppNames.Learn(_config.AppNames);

        ReadTheme();
        _reverseKnobOrder = _config.ReverseKnobOrder;
        ReverseKnobOrderRuntime = _reverseKnobOrder;
        _showOverlay = _config.ShowOverlay;
        _overlayStyle = _config.OverlayStyle;
        _overlayX = _config.OverlayX ?? 100;
        _overlayY = _config.OverlayY ?? 100;
        _overlayHide = _config.OverlayHideSeconds;
        _ovNeedle = _config.OverlayNeedle;
        _ovNumber = _config.OverlayNumber;
        _ovName = _config.OverlayName;
        _ovShowAll = _config.OverlayShowAll;
        _ovIndicator = _config.OverlayIndicator;
        _ovSound = _config.OverlaySound;
        _ovClickable = _config.OverlayClickable;
        _ovBackground = _config.OverlayBackground;
        _ovScale = _config.OverlayScale;
        _uiScale = Math.Clamp(_config.UiScale, 75, 150);
        _connIndicator = _config.ConnectionIndicator;
        _showSoundLevels = _config.ShowSoundLevels;
        _lessPower = _config.LessPower;
        _ovOpacity = _config.OverlayOpacity;
        ReadOverlayLook();
        _checkUpdates = _config.CheckForUpdates;
        _previewUpdates = _config.PreviewUpdates;

        Targets.Add(KnobTarget.None);
        Targets.Add(KnobTarget.Master);
        BuildKnobs();
        BuildPresets();
        RefreshClaimed();

        SaveCommand = new RelayCommand(Save, () => _dirty);
        RevertCommand = new RelayCommand(Revert, () => _dirty);
        InitPresetCommands();
        StartPresence();
        // The migrations above change the loaded config, not the user's edits: start clean, so Save only shows after a real change.
        Dirty = false;
        _savedJson = StateJson();
        _lastState = _savedJson;
        OpenSettingsCommand = new RelayCommand(() => SettingsOpen = true);
        ToggleSidebarCommand = new RelayCommand(() => SidebarExpanded = !SidebarExpanded);
        UndoCommand = new RelayCommand(Undo, () => _undo.Count > 0);
        RedoCommand = new RelayCommand(Redo, () => _redo.Count > 0);
        UnhideAppCommand = new RelayCommand<string>(UnhideApp);

        _ = Task.Run(ProcessAsync);
        StartSerial();
        _ = RefreshAppsAsync();
        _ = ApplyVirtualLevelsAsync();
        _ = CheckMicrophonesAsync();

        StatusText = string.IsNullOrEmpty(error)
            ? "Starting..."
            : $"Config could not be read and was moved aside ({error})";
    }

    /// <summary>Raised on the UI thread with the knob index and its level, for the on-screen overlay.</summary>
    public event EventHandler<(int Knob, int Level)>? LevelShown;

    /// <summary>Asks the window to open the calibration page.</summary>
    public event EventHandler? CalibrationRequested;

    public ObservableCollection<KnobViewModel> Knobs { get; } = new();

    /// <summary>One shared list for every target dropdown.</summary>
    public ObservableCollection<KnobTarget> Targets { get; } = new();

    public ObservableCollection<string> HiddenNames { get; } = new();

    /// <summary>The colour themes to choose from.</summary>
    public IReadOnlyList<ThemePalettes.Mode> ModeOptions => ThemePalettes.Modes;

    /// <summary>The accent presets, shown as colour swatches.</summary>
    public IReadOnlyList<ThemePalettes.Accent> AccentOptions => ThemePalettes.Accents.Append(ThemePalettes.Custom(_customHex)).ToList();

    private string _customHex = "#E8590C";
    private string _font = "";

    private ThemePalettes.Accent ResolveAccent(string? name) =>
        string.Equals(name, ThemePalettes.CustomName, StringComparison.OrdinalIgnoreCase) ? ThemePalettes.Custom(_customHex) : ThemePalettes.AccentByName(name);

    /// <summary>Takes the theme, accent, font and style from the config and shows them.</summary>
    private void ReadTheme()
    {
        _mode = ThemePalettes.ModeByName(_config.Theme);
        _customHex = ThemePalettes.NormalHex(_config.AccentCustom) ?? "#E8590C";
        _font = _config.FontFamily ?? "";
        ThemePalettes.ApplyFont(_font);
        _accent = ResolveAccent(_config.Accent);
        _style = StyleChoice.Read(_config.Style, _config.StyleParts);
        _logo = Themes.Logo.ByName(_config.Logo);
        App.SetStyle(_style);
        App.SetTheme(_mode, _accent);
        App.SetLogo(_logo);
    }

    /// <summary>True while the accent is the custom colour, which is when its colour box is shown.</summary>
    public bool IsCustomAccent => _accent.Name == ThemePalettes.CustomName;

    /// <summary>The custom accent as #RRGGBB. Text that is not a colour is ignored.</summary>
    public string CustomAccentHex
    {
        get => _customHex;
        set
        {
            string? hex = ThemePalettes.NormalHex(value);
            if (hex is null || hex == _customHex)
            {
                Changed(nameof(CustomAccentHex));   // puts the box back to the last good colour
                return;
            }
            _customHex = hex;
            if (IsCustomAccent) { _accent = ThemePalettes.Custom(_customHex); App.SetTheme(_mode, _accent); }
            Changed(nameof(CustomAccentHex), nameof(AccentOptions), nameof(SelectedAccent));
            MarkDirty();
        }
    }

    /// <summary>The font of all text; empty is the default.</summary>
    public string FontName
    {
        get => _font;
        set
        {
            value ??= "";
            if (value == _font) return;
            _font = value;
            ThemePalettes.ApplyFont(_font);
            Changed(nameof(FontName), nameof(FontLabel));
            MarkDirty();
        }
    }

    public string FontLabel => _font.Length == 0 ? "Default (Segoe UI Variable)" : _font;

    /// <summary>The installed fonts that can show text; read once, because listing them takes a moment.</summary>
    public IReadOnlyList<string> FontChoices => _fontChoices ??= ThemePalettes.TextFonts();
    private IReadOnlyList<string>? _fontChoices;



    /// <summary>Raised after the app list was rebuilt, so an open dropdown can show the new apps.</summary>
    public event EventHandler? AppsRefreshed;

    /// <summary>Shown under the refresh button, so the user can see that the list was updated.</summary>

    public ICommand SaveCommand { get; }

    public ICommand RevertCommand { get; }

    public ICommand UndoCommand { get; }

    /// <summary>Opens the sidebar to show the names, or closes it to icons only.</summary>
    public ICommand ToggleSidebarCommand { get; }

    public ICommand OpenSettingsCommand { get; }

    public ICommand RedoCommand { get; }



    public ICommand UnhideAppCommand { get; }



    /// <summary>Asks GitHub for the newest release and reports it in the status line. Nothing is installed.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value, nameof(StatusText));
    }

    private string _connectionDetail = "";

    /// <summary>What the connection is doing, such as the port it waits for. Unlike StatusText, nothing else writes here.</summary>
    public string ConnectionDetail
    {
        get => _connectionDetail;
        private set => SetField(ref _connectionDetail, value, nameof(ConnectionDetail), nameof(ConnectionProblem));
    }

    /// <summary>The notice on Home while the knob box is away.</summary>
    public string ConnectionProblem => $"The knob box is not connected. {_connectionDetail}";

    public bool Connected
    {
        get => _connected;
        private set => SetField(ref _connected, value, nameof(Connected), nameof(ConnectionText), nameof(FlashReminder), nameof(PinsAvailable), nameof(PinsHint));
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
            Changed(nameof(ReverseKnobOrder), nameof(PinRows));
            MarkDirty();
        }
    }

    public IReadOnlyList<Choice> OverlayStyles { get; } = new[]
    {
        new Choice("dial", "Dial"),
        new Choice("ring", "Slim ring"),
        new Choice("bar", "Bar"),
        new Choice("both", "Large number and bar"),
    };

    /// <summary>Quick positions for the overlay. Each sets X and Y; any other X and Y shows as Custom.</summary>
    private static readonly (string Name, string Label, double X, double Y)[] PositionPresets =
    {
        ("TopLeft", "Top left", 0, 0),
        ("TopCentre", "Top centre", 50, 0),
        ("TopRight", "Top right", 100, 0),
        ("Centre", "Centre", 50, 50),
        ("BottomLeft", "Bottom left", 0, 100),
        ("BottomCentre", "Bottom centre", 50, 100),
        ("BottomRight", "Bottom right", 100, 100),
    };

    private const string CustomPosition = "Custom";

    public IReadOnlyList<Choice> OverlayPositions { get; } =
        PositionPresets.Select(p => new Choice(p.Name, p.Label)).Append(new Choice(CustomPosition, "Custom")).ToList();

    /// <summary>The preset that matches X and Y, or Custom. Choosing a preset moves the overlay there.</summary>
    public string OverlayPosition
    {
        get
        {
            foreach (var p in PositionPresets)
                if (Math.Abs(p.X - _overlayX) < 0.5 && Math.Abs(p.Y - _overlayY) < 0.5) return p.Name;
            return CustomPosition;
        }
        set
        {
            foreach (var p in PositionPresets)
            {
                if (p.Name != value) continue;
                _overlayX = p.X;
                _overlayY = p.Y;
                Changed(nameof(OverlayX), nameof(OverlayY), nameof(OverlayPosition));
                MarkDirty();
                return;
            }
            Changed(nameof(OverlayPosition));   // Custom: nothing to move; keep showing the match
        }
    }

    /// <summary>Overlay position across the screen, 0 (left) to 100 (right).</summary>
    public double OverlayX
    {
        get => _overlayX;
        set
        {
            value = Math.Clamp(Math.Round(value), 0, 100);
            if (value == _overlayX) return;
            _overlayX = value;
            Changed(nameof(OverlayX), nameof(OverlayPosition));
            MarkDirty();
        }
    }

    /// <summary>Overlay position down the screen, 0 (top) to 100 (bottom).</summary>
    public double OverlayY
    {
        get => _overlayY;
        set
        {
            value = Math.Clamp(Math.Round(value), 0, 100);
            if (value == _overlayY) return;
            _overlayY = value;
            Changed(nameof(OverlayY), nameof(OverlayPosition));
            MarkDirty();
        }
    }

    public string OverlayStyle
    {
        get => _overlayStyle;
        set { if (value == _overlayStyle) return; _overlayStyle = value; Changed(nameof(OverlayStyle), nameof(OverlayIsDial), nameof(OverlayHasName)); MarkDirty(); }
    }

    /// <summary>The needle and the dot belong to the dial and the ring; the knob's name belongs to the bars.</summary>
    public bool OverlayIsDial => _overlayStyle is "dial" or "ring";
    public bool OverlayHasName => !OverlayIsDial;

    public double OverlayHideSeconds
    {
        get => _overlayHide;
        set { if (Math.Abs(value - _overlayHide) < 0.01) return; _overlayHide = value; Changed(nameof(OverlayHideSeconds)); MarkDirty(); }
    }

    public bool OverlayNeedle { get => _ovNeedle; set { if (value == _ovNeedle) return; _ovNeedle = value; Changed(nameof(OverlayNeedle)); MarkDirty(); } }

    public bool OverlayNumber { get => _ovNumber; set { if (value == _ovNumber) return; _ovNumber = value; Changed(nameof(OverlayNumber)); MarkDirty(); } }

    /// <summary>Shows which knob moved ("Knob 2") on the overlay.</summary>
    public bool OverlayName { get => _ovName; set { if (value == _ovName) return; _ovName = value; Changed(nameof(OverlayName)); MarkDirty(); } }
    public bool OverlayShowAll { get => _ovShowAll; set { if (value == _ovShowAll) return; _ovShowAll = value; Changed(nameof(OverlayShowAll)); MarkDirty(); } }
    public bool OverlayClickable { get => _ovClickable; set { if (value == _ovClickable) return; _ovClickable = value; Changed(nameof(OverlayClickable)); MarkDirty(); } }

    public bool OverlayIndicator { get => _ovIndicator; set { if (value == _ovIndicator) return; _ovIndicator = value; Changed(nameof(OverlayIndicator)); MarkDirty(); } }

    /// <summary>Whether the overlay's level moves with the sound of the knob's targets.</summary>
    public bool OverlaySound { get => _ovSound; set { if (value == _ovSound) return; _ovSound = value; Changed(nameof(OverlaySound)); ReadSoundLevelsWhenShown(); MarkDirty(); } }

    /// <summary>Shows the knob's number: in the dial, and before a name on the bar styles.</summary>
    public bool OverlayIndex { get => _ovIndex; set { if (value == _ovIndex) return; _ovIndex = value; Changed(nameof(OverlayIndex)); MarkDirty(); } }

    /// <summary>Overlay text colour as #RRGGBB. Text that is not a colour is ignored.</summary>
    public string OverlayTextColor { get => _ovTextColor; set => SetOverlayColour(ref _ovTextColor, value, false, nameof(OverlayTextColor)); }

    public string OverlayBackgroundColor { get => _ovBackColor; set => SetOverlayColour(ref _ovBackColor, value, false, nameof(OverlayBackgroundColor)); }

    /// <summary>The level's colour as #RRGGBB; empty follows the accent colour.</summary>
    public string OverlayBarColor { get => _ovBarColor; set => SetOverlayColour(ref _ovBarColor, value, true, nameof(OverlayBarColor)); }

    public string OverlayHaloColor { get => _ovHaloColor; set => SetOverlayColour(ref _ovHaloColor, value, false, nameof(OverlayHaloColor)); }

    public IReadOnlyList<Choice> OverlayHaloModes { get; } = new[]
    {
        new Choice("off", "No halo"), new Choice("text", "Around the text"), new Choice("all", "Around text and shapes"),
    };

    /// <summary>"text", "all" or "off".</summary>
    public string OverlayHalo
    {
        get => _ovHalo;
        set { if (value == _ovHalo || value is not ("text" or "all" or "off")) return; _ovHalo = value; Changed(nameof(OverlayHalo), nameof(OverlayHaloOn)); MarkDirty(); }
    }

    /// <summary>False when the halo is off, which greys out its colour and size.</summary>
    public bool OverlayHaloOn => _ovHalo != "off";

    public int OverlayHaloSize { get => _ovHaloSize; set { var v = Math.Clamp(value, 1, 20); if (v == _ovHaloSize) return; _ovHaloSize = v; Changed(nameof(OverlayHaloSize)); MarkDirty(); } }

    private void SetOverlayColour(ref string field, string? value, bool allowEmpty, string name)
    {
        string? hex = allowEmpty && string.IsNullOrWhiteSpace(value) ? "" : ThemePalettes.NormalHex(value);
        if (hex is null || hex == field) return;
        field = hex;
        Changed(name);
        MarkDirty();
    }

    /// <summary>Reads the overlay's index, colours and halo from the config. Missing or bad values get the defaults.</summary>
    private void ReadOverlayLook()
    {
        _ovIndex = _config.OverlayIndex ?? _config.OverlayName;
        _ovTextColor = ThemePalettes.NormalHex(_config.OverlayTextColor) ?? "#FFFFFF";
        _ovBackColor = ThemePalettes.NormalHex(_config.OverlayBackgroundColor) ?? "#202020";
        _ovBarColor = string.IsNullOrWhiteSpace(_config.OverlayBarColor) ? "" : ThemePalettes.NormalHex(_config.OverlayBarColor) ?? "";
        _ovHalo = _config.OverlayHalo is "text" or "all" or "off" ? _config.OverlayHalo : "text";
        _ovHaloSize = Math.Clamp(_config.OverlayHaloSize, 1, 20);
        _ovHaloColor = ThemePalettes.NormalHex(_config.OverlayHaloColor) ?? "#000000";
    }

    /// <summary>The settings of a new config: what a double-click on a slider goes back to.</summary>
    public AppConfig Defaults { get; } = AppConfig.FromJson("{}");

    /// <summary>Puts the overlay's parts, colours, background and halo back to the defaults. Size, position and timing stay.</summary>
    public void ResetOverlayLook()
    {
        OverlayStyle = "dial";
        OverlayNeedle = false;
        OverlayNumber = true;
        OverlayName = true;
        OverlayIndex = true;
        OverlayIndicator = true;
        OverlaySound = true;
        OverlayShowAll = false;
        OverlayBackground = true;
        OverlayOpacity = Defaults.OverlayOpacity;
        OverlayTextColor = "#FFFFFF";
        OverlayBackgroundColor = "#202020";
        OverlayBarColor = "";
        OverlayHalo = "text";
        OverlayHaloSize = Defaults.OverlayHaloSize;
        OverlayHaloColor = "#000000";
    }

    public bool OverlayBackground { get => _ovBackground; set { if (value == _ovBackground) return; _ovBackground = value; Changed(nameof(OverlayBackground)); MarkDirty(); } }

    public IReadOnlyList<Choice> ConnectionIndicators { get; } = new[] { new Choice("plug", "Animated plug"), new Choice("dot", "Dot") };

    /// <summary>Start with Windows. Applies at once: it is a Windows setting, not part of the saved file.</summary>
    public bool StartWithWindows
    {
        get => App.IsAutostartEnabled();
        set { App.SetAutostart(value); Changed(nameof(StartWithWindows)); }
    }

    // ---------------------------------------------------------------- live sound levels

    private static readonly TimeSpan SoundEvery = TimeSpan.FromMilliseconds(50);

    private CancellationTokenSource? _soundStop;

    /// <summary>Whether each knob's slider moves with the sound of its targets.</summary>
    public bool ShowSoundLevels
    {
        get => _showSoundLevels;
        set
        {
            if (value == _showSoundLevels) return;
            _showSoundLevels = value;
            Changed(nameof(ShowSoundLevels));
            ReadSoundLevelsWhenShown();
            MarkDirty();
        }
    }

    private bool _lessPower;

    /// <summary>For slow PCs: turns off what costs the most. The switches it overrules keep their own setting for later.</summary>
    public bool LessPower
    {
        get => _lessPower;
        set
        {
            if (value == _lessPower) return;
            _lessPower = value;
            PowerChanged();
            MarkDirty();
        }
    }

    /// <summary>Whether the live sound levels can be switched on.</summary>
    public bool SoundLevelsAvailable => !_lessPower;

    private void PowerChanged()
    {
        Changed(nameof(LessPower), nameof(SoundLevelsAvailable));
        ReadSoundLevelsWhenShown();
        _presenceTimer.Interval = PresenceEvery;
    }

    private bool _cardsInView;

    /// <summary>Whether the knob cards can be seen. The window tells it.</summary>
    public bool CardsInView
    {
        get => _cardsInView;
        set
        {
            _cardsInView = value;
            ReadSoundLevelsWhenShown();
        }
    }

    private bool _overlayInView;

    /// <summary>Whether the overlay is on the screen. The window tells it.</summary>
    public bool OverlayInView
    {
        get => _overlayInView;
        set
        {
            _overlayInView = value;
            ReadSoundLevelsWhenShown();
        }
    }

    private bool SoundOnCards => SoundLevelsAvailable && _showSoundLevels && _cardsInView;

    private bool SoundOnOverlay => SoundLevelsAvailable && _ovSound && _overlayInView;

    /// <summary>How loud each knob is right now, 0 to 1, for the overlay. Empty when it shows none.</summary>
    public event Action<IReadOnlyList<double>>? OverlaySoundRead;

    /// <summary>Whether the sound levels are being read right now.</summary>
    internal bool ReadsSoundLevels => _soundStop is not null;

    /// <summary>Reads how loud each knob's targets are, about 20 times a second, but only while someone wants and can see it.</summary>
    private void ReadSoundLevelsWhenShown()
    {
        bool read = SoundOnCards || SoundOnOverlay;
        if (read == ReadsSoundLevels) return;
        if (read)
        {
            _soundStop = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            _ = ReadSoundLevelsAsync(_soundStop.Token);
        }
        else
        {
            _soundStop!.Cancel();
            _soundStop = null;
        }
    }

    /// <summary>One reading after the other: the next one waits until the cards show the last, so nothing piles up on a busy PC.</summary>
    private async Task ReadSoundLevelsAsync(CancellationToken stop)
    {
        SoundLevels? levels = null;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                KnobViewModel[] knobs = Knobs.ToArray();
                var targets = knobs.Select(knob => knob.Chosen.ToArray()).ToArray();
                float[] peaks = await Task.Run(() => (levels ??= new SoundLevels()).Read(targets, _claimed));
                for (int i = 0; i < knobs.Length; i++) knobs[i].SetSound(peaks[i], SoundOnCards);
                OverlaySoundRead?.Invoke(SoundOnOverlay ? knobs.Select(knob => knob.Loudness).ToArray() : []);
                await Task.Delay(SoundEvery, stop);
            }
        }
        catch (OperationCanceledException) { /* switched off, or the cards are out of sight */ }
        catch (Exception ex)
        {
            Services.MixerLog.Throttled("levels", $"sound levels stopped: {ex}", TimeSpan.FromSeconds(30));
        }
        levels?.Dispose();
        foreach (KnobViewModel knob in Knobs) knob.ClearSound();
        OverlaySoundRead?.Invoke([]);
    }

    private bool _micListening;

    /// <summary>The loudness of a microphone changed; the open microphone list redraws its readings.</summary>
    public event Action? MicLevelsChanged;

    /// <summary>True while any microphone is being played through the speakers. Lights the sidebar's microphone button.</summary>
    public bool MicListening { get => _micListening; private set => SetField(ref _micListening, value, nameof(MicListening)); }

    /// <summary>Every connected microphone.</summary>
    public IReadOnlyList<MicInfo> Microphones() => _monitor.List();

    public bool MicIsListening(string id) => _monitor.IsListening(id);

    public int MicLevel(string id) => _monitor.LevelPercent(id);

    /// <summary>The microphone list opened: read every microphone's loudness, so you can see which one reacts.</summary>
    public void MicTestOpened() => _monitor.Watch(true);

    /// <summary>The list closed: stop reading the ones that are not being listened to.</summary>
    public void MicTestClosed() => _monitor.Watch(false);

    /// <summary>Plays a microphone through the speakers, or stops it. It is never saved and ends by itself after a minute.</summary>
    public void ToggleMicListening(string id)
    {
        string? problem = _monitor.Listen(id, !_monitor.IsListening(id));
        if (problem is not null) StatusText = problem;
        RefreshMicListening();
    }

    private void RefreshMicListening() => MicListening = _monitor.AnyListening;

    /// <summary>The logo of the window, the taskbar and the tray. Applied straight away.</summary>
    public Themes.Logo SelectedLogo { get => _logo; set { if (value is null || value == _logo) return; _logo = value; App.SetLogo(value); Changed(nameof(SelectedLogo)); MarkDirty(); } }
    private Themes.Logo _logo = Themes.Logo.Knob;

    public IReadOnlyList<Themes.Logo> LogoOptions => Themes.Logo.All;

    public string ConnectionIndicator { get => _connIndicator; set { if (value == _connIndicator) return; _connIndicator = value; Changed(nameof(ConnectionIndicator)); MarkDirty(); } }

    /// <summary>The size of the window's contents in percent; 100 is normal.</summary>
    public int UiScale { get => _uiScale; set { var v = Math.Clamp(value, 75, 150); if (v == _uiScale) return; _uiScale = v; Changed(nameof(UiScale)); MarkDirty(); } }
    public int OverlayScale { get => _ovScale; set { var v = Math.Clamp(value, 50, 200); if (v == _ovScale) return; _ovScale = v; Changed(nameof(OverlayScale)); MarkDirty(); } }


    /// <summary>Opacity of the overlay's dark background.</summary>
    public double OverlayOpacity { get => _ovOpacity; set { if (Math.Abs(value - _ovOpacity) < 0.005) return; _ovOpacity = value; Changed(nameof(OverlayOpacity), nameof(OverlayOpacityPercent)); MarkDirty(); } }

    private static int WholePercent(double share) => (int)Math.Round(share * 100);

    public int DefaultOpacityPercent => WholePercent(Defaults.OverlayOpacity);

    /// <summary>The background opacity as a whole percentage, for the slider and its value box.</summary>
    public int OverlayOpacityPercent { get => WholePercent(_ovOpacity); set => OverlayOpacity = Math.Clamp(value, 0, 100) / 100.0; }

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

    /// <summary>Opens the calibration page, for all knobs.</summary>
    public void OpenCalibration()
    {
        if (Knobs.Count > 0) CalibrationRequested?.Invoke(this, EventArgs.Empty);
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

    private void Changed(params string[] names)
    {
        foreach (string name in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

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
            Changed(nameof(IsCustomAccent));
            MarkDirty();
        }
    }

    /// <summary>The ready-made styles to choose from.</summary>
    public IReadOnlyList<ThemeStyles.Style> StyleOptions => ThemeStyles.Styles;

    /// <summary>How the parts look, apart from the colours. Choosing another style drops the parts changed in this one.</summary>
    public ThemeStyles.Style SelectedStyle
    {
        get => _style.Style;
        set
        {
            if (value is null || value == _style.Style) return;
            ChangeStyle(StyleChoice.Read(value.Name, null));
        }
    }

    /// <summary>Every part of the style with its options, to change one at a time.</summary>
    public IReadOnlyList<StylePartViewModel> StyleParts => _styleParts ??= ThemeStyles.Parts
        .Select(p => new StylePartViewModel(p, () => _style.OptionOf(p.Name), option => ChangeStyle(_style.With(p.Name, option)))).ToList();
    private IReadOnlyList<StylePartViewModel>? _styleParts;

    private void ChangeStyle(StyleChoice choice)
    {
        _style = choice;
        App.SetStyle(_style);
        StyleShown();
        MarkDirty();
    }

    /// <summary>Tells the settings and the window that the style changed.</summary>
    private void StyleShown()
    {
        Changed(nameof(SelectedStyle));
        foreach (StylePartViewModel part in StyleParts) part.Refresh();
    }

    /// <summary>
    /// Moves a knob's settings (name, targets, calibration) to another place: the knob box's knob at that place then
    /// drives them. The others shift along, and presets that name knobs follow them.
    /// </summary>
    public void MoveKnob(int from, int to)
    {
        int n = _config.Knobs.Count;
        if (from == to || from < 0 || to < 0 || from >= n || to >= n) return;
        WriteToConfig();
        var order = Enumerable.Range(0, n).ToList();   // order[newIndex] = oldIndex
        order.RemoveAt(from);
        order.Insert(to, from);
        _config.Knobs = order.Select(i => _config.Knobs[i]).ToList();
        RemapPresetKnobs(old => order.IndexOf(old));
        BuildKnobs();
        _serial.RequestPositions();
        MarkDirty();
    }

    /// <summary>Removes one knob; the ones after it move up a place. At least one knob stays.</summary>
    public void RemoveKnob(int index)
    {
        if (_config.Knobs.Count <= 1 || index < 0 || index >= _config.Knobs.Count) return;
        WriteToConfig();
        _config.Knobs.RemoveAt(index);
        _config.KnobCount = _config.Knobs.Count;
        RemapPresetKnobs(old => old == index ? -1 : old > index ? old - 1 : old);
        BuildKnobs();
        _serial.RequestPositions();
        RebuildTargets(Array.Empty<string>());
        Changed(nameof(KnobCount), nameof(CanAddKnob), nameof(PinRows));
        MarkDirty();
    }

    /// <summary>Points every preset's knobs at their new places; -1 drops the knob from the preset.</summary>
    private void RemapPresetKnobs(Func<int, int> map)
    {
        foreach (PresetViewModel preset in Presets)
        {
            var moved = preset.Knobs.Select(map).Where(k => k >= 0).Distinct().ToList();
            preset.Knobs.Clear();
            foreach (int k in moved) preset.Knobs.Add(k);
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
        var previous = Knobs.ToList();
        Knobs.Clear();
        for (int i = 0; i < _config.Knobs.Count; i++)
        {
            var knob = new KnobViewModel(i, _config.Knobs[i], Targets);
            if (i < previous.Count)
            {
                knob.CopyReadingFrom(previous[i]);
                if (knob.Reverse != previous[i].Reverse) Post(() => UseReadingAgain(knob.Index));   // once all cards are there
            }
            // Only the knob's settings count as unsaved changes. Live readings, the level, and the running-app dots do not.
            knob.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(KnobViewModel.Reverse) or nameof(KnobViewModel.UseHardware) or nameof(KnobViewModel.HoldLevel) or nameof(KnobViewModel.ShowInOverlay) or nameof(KnobViewModel.Calibration) or nameof(KnobViewModel.Name)
                    or nameof(KnobViewModel.ChosenText) or nameof(KnobViewModel.IsAssigned))
                    MarkDirty();
                // The level of a knob the knob box does not move is its setting (it starts there); for the others it is a live reading.
                else if (e.PropertyName == nameof(KnobViewModel.Level) && !knob.UseHardware && !_turningByPreset)
                    MarkDirty();
            };
            knob.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(KnobViewModel.Reverse) or nameof(KnobViewModel.Calibration)) UseReadingAgain(knob.Index);
                if (e.PropertyName == nameof(KnobViewModel.Name))
                    foreach (PresetViewModel p in Presets) p.RefreshTargetsText();
            };
            knob.LevelChangedByUser += (_, level) => _work.Writer.TryWrite(new Work(knob.Index, level, FromHardware: false));
            Knobs.Add(knob);
        }
    }

    /// <summary>
    /// Handles a knob's last reading once more, as if the knob box had just sent it: after a change of Reverse or the calibration the
    /// slider and the volume follow at once, not only when the knob is turned. Nothing happens before a first reading.
    /// </summary>
    private void UseReadingAgain(int index)
    {
        if (_lastRaw.TryGetValue(index, out int raw))
            _work.Writer.TryWrite(new Work(ReverseKnobOrderRuntime ? _config.Knobs.Count - 1 - index : index, raw, FromHardware: true));
    }

    /// <summary>A pending change: a physical frame (value is the raw reading) or a slider move (value is the level).</summary>
    public readonly record struct Work(int KnobIndex, int Value, bool FromHardware);

    /// <summary>Applies queued changes to the mixer. Runs on a background thread.</summary>
    private readonly ConcurrentDictionary<int, int> _lastRaw = new();
    private readonly DateTime _startedAt = DateTime.UtcNow;

    private async Task ProcessAsync()
    {
        var batch = new List<Work>();
        await foreach (Work first in _work.Reader.ReadAllAsync(_cts.Token))
        {
            // A knob turned quickly sends many readings. When setting the volume is slower than they come in, they
            // would queue up and the volume and the overlay would trail behind the knob. So whatever is waiting is
            // taken at once, and only the newest change per knob is applied. While a knob is being calibrated every
            // reading counts (the sweep needs the ends), so nothing is skipped then.
            batch.Clear();
            batch.Add(first);
            while (_work.Reader.TryRead(out Work more)) batch.Add(more);
            IEnumerable<Work> todo = batch.Count > 1 && !Knobs.ToList().Any(k => k.IsRecording) ? Newest(batch) : batch;
            foreach (Work item in todo)
            {
                // One bad reading or change is logged and skipped; it must never stop the knobs for good.
                try { ProcessOne(item); }
                catch (Exception ex) { Services.MixerLog.Throttled("error-work", $"knob change skipped after an error: {ex}", TimeSpan.FromSeconds(10)); }
            }
        }
    }

    /// <summary>The newest change per knob (and per kind: knob box or slider), in the order they came.</summary>
    public static List<Work> Newest(IReadOnlyList<Work> batch)
    {
        var last = new Dictionary<(int, bool), int>();
        for (int i = 0; i < batch.Count; i++) last[(batch[i].KnobIndex, batch[i].FromHardware)] = i;
        return last.Values.OrderBy(i => i).Select(i => batch[i]).ToList();
    }

    /// <summary>Applies one queued change: a physical frame, or a slider or preset move.</summary>
    private void ProcessOne(Work item)
    {
        if (item.KnobIndex >= Knobs.Count)
            return;

        int index = item.FromHardware && ReverseKnobOrderRuntime ? Knobs.Count - 1 - item.KnobIndex : item.KnobIndex;
        KnobViewModel knob = Knobs[index];
        int level = item.Value;

        // A knob set to ignore the knob box: its potentiometer changes nothing (a virtual knob, or one acting up).
        if (item.FromHardware && !knob.UseHardware)
            return;

        // A preset holds this knob: the knob box's small wobble does not undo it, a real turn takes the knob back.
        if (item.FromHardware && _heldKnobs.TryGetValue(index, out int heldRaw))
        {
            if (Math.Abs(item.Value - heldRaw) < HandTurn * KnobMath.RawPerPercent)
                return;
            _heldKnobs.TryRemove(index, out _);
            Post(() => ReleaseKnob(index));
        }

        if (item.FromHardware)
        {
            int raw = item.Value;
            // Look the card up again on the UI thread: if the cards were rebuilt meanwhile, the new card gets the value.
            Post(() => { if (index < Knobs.Count) Knobs[index].SetPhysical(raw); });
            level = knob.LevelAt(raw);
            int shown = level;
            // The board resends every knob on connect. Only a real change shows the overlay.
            // Raw readings also change within one percent; that is not worth showing unless a calibration makes it a step.
            bool moved = _lastRaw.TryGetValue(knob.Index, out int previous)
                && (KnobMath.ToPercent(previous) != KnobMath.ToPercent(raw) || knob.LevelAt(previous) != level)
                && DateTime.UtcNow - _startedAt > TimeSpan.FromSeconds(5);
            _lastRaw[knob.Index] = raw;
            if (moved) Post(() => LevelShown?.Invoke(this, (knob.Index, shown)));
        }

        float volume = KnobMath.ToVolume(level);
        // A knob dropping to zero is the thing to explain when a volume "goes back to zero": say who asked for it.
        if (level == 0)
            Services.MixerLog.Throttled($"zero{knob.Index}",
                $"knob {knob.Index + 1} set to 0 by {(item.FromHardware ? $"the knob box (raw {item.Value})" : "the slider, a preset or the card")}",
                TimeSpan.FromSeconds(2));
        try
        {
            // A knob can control several targets: every one of them follows the knob.
            foreach (KnobTarget target in knob.Chosen.ToList())
            {
                // A target a preset has set directly stays at the preset's level until the preset is switched off.
                if (_heldTargets.ContainsKey(target)) continue;
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                int changed = _mixer.Apply(target, volume, _claimed, knob.HoldLevel);
                double ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                if (ms > 50)
                    Services.MixerLog.Throttled($"slow{target}", $"knob {knob.Index + 1}: setting '{target}' took {ms:0} ms", TimeSpan.FromSeconds(30));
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

    private async Task RefreshAppsAsync()
    {
        IReadOnlyList<string> apps = await Task.Run(() =>
        {
            try { return _mixer.ListApplications(); }
            catch (Exception) { return Array.Empty<string>(); }
        });

        Post(() =>
        {
            RebuildTargets(apps);
            AppsRefreshed?.Invoke(this, EventArgs.Empty);
        });
    }

    private void RebuildTargets(IReadOnlyList<string> apps)
    {
        _suppressDirty++;
        try { RebuildTargetsCore(apps); }
        finally { _suppressDirty--; }

        // Apps found playing sound, and the names of games, are remembered automatically. That is not an edit by the user, so it is saved
        // straight away when nothing else is unsaved, and never shows up as an unsaved change.
        bool isNew = _known.Count > _config.KnownApps.Count || AppNames.All.Count > _config.AppNames.Count;
        if (isNew && !_dirty && !_restoring)
        {
            WriteToConfig();
            try { _config.Save(_configPath); }
            catch (Exception) { /* remembered again on the next refresh */ }
            _savedJson = _config.ToJson();
            _lastState = _savedJson;
        }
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
            .OrderBy(AppNames.Of, MenuOrder.Names);

        var list = new List<KnobTarget> { KnobTarget.None, KnobTarget.Master, KnobTarget.AllMicrophones, KnobTarget.Microphone };
        // Each microphone by name, plus any chosen one that is unplugged right now, so it stays listed.
        var mics = _mixer.ListMicrophones()
            .Concat(Knobs.SelectMany(k => k.Chosen).Where(t => t.Kind == TargetKind.Microphone && t.Name.Length > 0).Select(t => t.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, MenuOrder.Names);
        list.AddRange(mics.Select(KnobTarget.ForMicrophone));
        list.AddRange(new[] { KnobTarget.Focused, KnobTarget.OtherApps });
        list.AddRange(names.Select(KnobTarget.ForApplication));
        AppPresence.Microphones = new HashSet<string>(_mixer.ListMicrophones(), StringComparer.OrdinalIgnoreCase);

        // Update in place, so existing ComboBox selections keep working.
        for (int i = Targets.Count - 1; i >= 0; i--)
            if (!list.Contains(Targets[i]))
                Targets.RemoveAt(i);
        for (int i = 0; i < list.Count; i++)
        {
            int at = Targets.IndexOf(list[i]);
            if (at < 0) Targets.Insert(i, list[i]);
            else if (at != i) Targets.Move(at, i);   // a game whose name was learned has another place in the list
        }

        RebuildHiddenList();
    }

    private void RebuildHiddenList()
    {
        HiddenNames.Clear();
        foreach (string n in _hidden.Names.OrderBy(AppNames.Of, MenuOrder.Names))
            HiddenNames.Add(n);

        var all = _known.Concat(Knobs.SelectMany(k => k.Chosen)
                .Where(t => t.Kind == TargetKind.Application).Select(t => t.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, MenuOrder.Names)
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

    private readonly Stack<string> _undo = new();
    private readonly Stack<string> _redo = new();
    private string? _lastState;
    private bool _restoring;

    /// <summary>The whole editable state as JSON, without saving it.</summary>
    private string StateJson()
    {
        WriteToConfig();
        return _config.ToJson();
    }

    /// <summary>Remembers the state from before the latest change, so Ctrl+Z can return to it.</summary>
    private void RecordHistory()
    {
        if (_restoring) return;
        string now = StateJson();
        if (_lastState is null || now == _lastState)
        {
            _lastState = now;
            return;
        }
        _undo.Push(_lastState);
        _lastState = now;
        _redo.Clear();
        CommandManager.InvalidateRequerySuggested();
    }

    private void Undo()
    {
        if (_undo.Count == 0) return;
        _redo.Push(_lastState!);
        RestoreState(_undo.Pop());
    }

    private void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Push(_lastState!);
        RestoreState(_redo.Pop());
    }

    /// <summary>Puts a remembered state back on screen, as unsaved changes relative to the saved file.</summary>
    private void RestoreState(string json)
    {
        string saved = _savedJson;
        _restoring = true;
        try
        {
            _savedJson = json;
            Revert();
        }
        finally
        {
            _savedJson = saved;
            _restoring = false;
        }
        _lastState = json;
        Dirty = json != saved;
        CommandManager.InvalidateRequerySuggested();
        StatusText = Dirty ? "Undone or redone, not saved yet" : "Undone or redone, same as saved";
    }

    private void MarkDirty()
    {
        if (_suppressDirty > 0) return;
        RecordHistory();
        RefreshClaimed();
        Dirty = StateJson() != _savedJson;
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>The volume presets, in the order their hotkeys are registered.</summary>
    public ObservableCollection<PresetViewModel> Presets { get; } = new();

    /// <summary>Raised after a save, so the global hotkeys can be registered again.</summary>
    public event EventHandler? HotkeysChanged;

    public ICommand AddPresetCommand { get; private set; } = null!;

    private PresetViewModel? _selectedPreset;

    public ICommand SelectPresetCommand { get; private set; } = null!;

    /// <summary>The preset shown on the presets page.</summary>
    public PresetViewModel? SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (ReferenceEquals(value, _selectedPreset)) return;
            _selectedPreset = value;
            foreach (PresetViewModel p in Presets) p.IsNavSelected = ReferenceEquals(p, value);
            Changed(nameof(SelectedPreset));
        }
    }

    public ICommand RemovePresetCommand { get; private set; } = null!;

    public ICommand TestPresetCommand { get; private set; } = null!;

    private void BuildPresets()
    {
        Presets.Clear();
        foreach (PresetConfig config in _config.Presets)
            Presets.Add(WatchPreset(new PresetViewModel(config, Targets, Knobs, MarkDirty)));
        HotkeysChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AddPreset()
    {
        var preset = WatchPreset(new PresetViewModel(new PresetConfig(), Targets, Knobs, MarkDirty));
        Presets.Add(preset);
        HotkeysChanged?.Invoke(this, EventArgs.Empty);   // hotkeys are registered by position in the list
        SelectedPreset = preset;
        MarkDirty();
    }

    private void RemovePreset(PresetViewModel? preset)
    {
        if (preset is null || !Presets.Remove(preset)) return;
        HotkeysChanged?.Invoke(this, EventArgs.Empty);
        if (ReferenceEquals(SelectedPreset, preset)) SelectedPreset = Presets.FirstOrDefault();
        MarkDirty();
    }

    /// <summary>A preset's new or changed hotkey works straight away, before saving.</summary>
    private PresetViewModel WatchPreset(PresetViewModel preset)
    {
        preset.PropertyChanged += (_, e) =>
        {
            // A new or changed hotkey works straight away, before saving.
            if (e.PropertyName is nameof(PresetViewModel.Hotkey) or nameof(PresetViewModel.Enabled))
                HotkeysChanged?.Invoke(this, EventArgs.Empty);
        };
        return preset;
    }

    // While a preset is on it holds what it set. A held knob ignores the knob box's small wobble, so the preset is not
    // undone by the next reading (the old presets were, which made a hotkey look as if it only worked sometimes).
    // A real turn of the knob by hand takes that knob back. A held target is left alone by the knob it is on.
    private readonly ConcurrentDictionary<int, int> _heldKnobs = new();               // knob index -> raw reading when held
    private readonly ConcurrentDictionary<KnobTarget, byte> _heldTargets = new();     // targets a preset set directly
    private bool _turningByPreset;

    /// <summary>How far the real knob has to move, in percent of its travel, before it counts as turned by hand.</summary>
    private const int HandTurn = 3;

    /// <summary>
    /// A preset's hotkey (or its Switch on button). The first press turns the preset's knobs to its level, as if they had
    /// been turned (the slider moves and the overlay shows it), and sets its other targets to that level. The next press
    /// puts everything back where it was.
    /// </summary>
    public void ApplyPreset(PresetViewModel preset)
    {
        if (preset.IsActive) { SwitchOff(preset); return; }

        // A preset that is on and shares a knob or a target with this one is switched off first, so the two never fight.
        foreach (PresetViewModel other in Presets.Where(p => p.IsActive && !ReferenceEquals(p, preset) && Overlaps(p, preset)).ToList())
            SwitchOff(other);

        preset.KnobsBefore.Clear();
        preset.Before.Clear();
        List<int> knobs = preset.Knobs.Where(k => k >= 0 && k < Knobs.Count).Distinct().ToList();
        foreach (int index in knobs)
        {
            KnobViewModel knob = Knobs[index];
            preset.KnobsBefore[index] = knob.Level;
            _heldKnobs[index] = knob.Raw;
            TurnKnob(knob, preset.Percent);
        }

        // Targets chosen on their own. One that is also on one of the preset's knobs simply follows that knob.
        HashSet<KnobTarget> onKnobs = knobs.SelectMany(k => Knobs[k].Chosen).ToHashSet();
        List<KnobTarget> direct = preset.Targets.Where(t => !onKnobs.Contains(t)).Distinct().ToList();
        foreach (KnobTarget target in direct)
        {
            float? before = null;
            try { before = _mixer.ReadVolume(target); } catch (Exception) { /* not there right now */ }
            preset.Before[target] = before;
            _heldTargets[target] = 0;
        }
        float volume = KnobMath.ToVolume(preset.Percent);
        Run(direct.Select(t => (t, volume)).ToList());

        preset.IsActive = true;
        Services.MixerLog.Throttled($"preset{preset.Name}", $"preset '{preset.Name}' on: {knobs.Count} knob(s) and {direct.Count} target(s) to {preset.Percent}%", TimeSpan.Zero);
        StatusText = $"Preset '{preset.Name}' on: {preset.Percent}%. Press its hotkey again to go back.";
    }

    /// <summary>Puts back what a preset changed: its knobs to where they were, its other targets to their volume from before.</summary>
    private void SwitchOff(PresetViewModel preset)
    {
        int knobsBack = 0;
        foreach ((int index, int level) in preset.KnobsBefore)
        {
            // A knob turned by hand in the meantime belongs to the knob box again: it stays where the hand put it.
            if (!_heldKnobs.TryRemove(index, out _) || index >= Knobs.Count) continue;
            TurnKnob(Knobs[index], level);
            knobsBack++;
        }

        var steps = new List<(KnobTarget Target, float Volume)>();
        foreach ((KnobTarget target, float? before) in preset.Before)
        {
            _heldTargets.TryRemove(target, out _);
            // A target that is on a knob goes back to that knob's level; any other to the volume it had before.
            KnobViewModel? knob = Knobs.FirstOrDefault(k => k.Chosen.Contains(target));
            if (knob is not null) steps.Add((target, KnobMath.ToVolume(knob.Level)));
            else if (before is float b) steps.Add((target, b));
        }
        Run(steps);

        preset.KnobsBefore.Clear();
        preset.Before.Clear();
        preset.IsActive = false;
        Services.MixerLog.Throttled($"preset{preset.Name}", $"preset '{preset.Name}' off: {knobsBack} knob(s) and {steps.Count} target(s) back", TimeSpan.Zero);
        StatusText = $"Preset '{preset.Name}' off: back to where it was";
    }

    private static bool Overlaps(PresetViewModel a, PresetViewModel b) =>
        a.Knobs.Intersect(b.Knobs).Any() || a.Targets.Intersect(b.Targets).Any();

    /// <summary>Turns a knob on screen, as if by hand: the slider moves, its targets follow, and the overlay shows it.</summary>
    private void TurnKnob(KnobViewModel knob, int level)
    {
        _turningByPreset = true;
        try { knob.Level = level; }
        finally { _turningByPreset = false; }
        LevelShown?.Invoke(this, (knob.Index, level));
    }

    /// <summary>
    /// The real knob was turned by hand while a preset held it: the knob box has it again. A preset left with nothing
    /// to hold counts as off, so its next hotkey press switches it on again.
    /// </summary>
    private void ReleaseKnob(int index)
    {
        foreach (PresetViewModel preset in Presets.Where(p => p.IsActive).ToList())
        {
            if (!preset.KnobsBefore.Remove(index)) continue;
            if (preset.KnobsBefore.Count == 0 && preset.Before.Count == 0) preset.IsActive = false;
            Services.MixerLog.Throttled($"release{index}", $"knob {index + 1} turned by hand: preset '{preset.Name}' lets go of it", TimeSpan.Zero);
        }
    }

    private void Run(List<(KnobTarget Target, float Volume)> steps) => Task.Run(() =>
    {
        foreach ((KnobTarget target, float volume) in steps)
        {
            try { _mixer.Apply(target, volume, _claimed); }
            catch (Exception) { /* A target that vanished is skipped; the others still change. */ }
        }
    });

    /// <summary>
    /// A knob the knob box does not move (a virtual knob, like the microphone) has no physical position, so nothing would
    /// ever set its targets. A moment after start each one is set to its own level (100 % unless changed), and the
    /// "Keep it at this level" switch then keeps a microphone there. What the targets really are afterwards goes to the log.
    /// </summary>
    private async Task ApplyVirtualLevelsAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        List<KnobViewModel> virtualKnobs = new();
        Post(() =>
        {
            foreach (KnobViewModel knob in Knobs.Where(k => !k.UseHardware))
            {
                virtualKnobs.Add(knob);
                _work.Writer.TryWrite(new Work(knob.Index, knob.Level, FromHardware: false));
            }
        });
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        foreach (KnobViewModel knob in virtualKnobs.ToList())
        {
            foreach (KnobTarget target in knob.Chosen.ToList())
            {
                float? now = null;
                try { now = _mixer.ReadVolume(target); } catch (Exception) { /* target not there right now */ }
                Services.MixerLog.Throttled($"virtual{knob.Index}{target}",
                    $"knob {knob.Index + 1} does not follow the knob box: set to {knob.Level}%, '{target}' is at {(now is { } v ? $"{Math.Round(v * 100)}%" : "not available")}",
                    TimeSpan.Zero);
            }
        }
    }

    /// <summary>
    /// Knobs switched to "Keep it at this level": every <see cref="MicCheckEvery"/> their targets are read, and one a
    /// program has changed is set back to the knob's level. For a microphone this does not rely on Windows' change
    /// reports, which can stop for good (the microphone was plugged in again, the PC slept), and reading each time also
    /// follows a change of the default microphone.
    /// </summary>
    private async Task CheckMicrophonesAsync()
    {
        using var timer = new PeriodicTimer(MicCheckEvery);
        try
        {
            while (await timer.WaitForNextTickAsync(_cts.Token).ConfigureAwait(false))
            {
                try { CheckMicrophones(); }
                catch (Exception ex) { Services.MixerLog.Throttled("error-miccheck", $"microphone check skipped after an error: {ex}", TimeSpan.FromMinutes(1)); }
            }
        }
        catch (OperationCanceledException) { /* closing */ }
    }

    private static readonly TimeSpan MicCheckEvery = TimeSpan.FromSeconds(2);

    private void CheckMicrophones()
    {
        var kept = Knobs.ToList().Where(k => k.HoldLevel).ToList();
        // Only the microphones a kept knob means right now stay held: not one that was the default earlier.
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (KnobViewModel knob in kept)
            foreach (KnobTarget target in knob.Chosen.ToList().Where(t => t.Kind is TargetKind.Microphone or TargetKind.AllMicrophones))
                ids.UnionWith(_mixer.MicrophoneIds(target));
        _mixer.KeepOnly(ids);

        foreach (KnobViewModel knob in kept)
        {
            float wanted = KnobMath.ToVolume(knob.Level);
            foreach (KnobTarget target in knob.Chosen.ToList())
            {
                // A target a preset holds keeps the preset's level until the preset is switched off.
                if (_heldTargets.ContainsKey(target)) continue;
                float? now = _mixer.ReadVolume(target, muteCounts: false);
                if (now is not float level || Math.Abs(level - wanted) <= 0.01f) continue;
                if (target.Kind == TargetKind.Microphone) _mixer.ListenAgain();
                _mixer.Apply(target, wanted, _claimed, keep: true, leaveMute: true);
                Services.MixerLog.Throttled($"micback{target}",
                    $"'{target}' was at {Math.Round(level * 100)}%, set back to {Math.Round(wanted * 100)}% (knob {knob.Index + 1})",
                    TimeSpan.FromSeconds(30));
            }
        }
    }

    private void InitPresetCommands()
    {
        AddPresetCommand = new RelayCommand(AddPreset);
        SelectPresetCommand = new MavcNg.App.Helpers.RelayCommand<PresetViewModel>(p => { if (p is not null) SelectedPreset = p; });
        RemovePresetCommand = new MavcNg.App.Helpers.RelayCommand<PresetViewModel>(RemovePreset);
        TestPresetCommand = new MavcNg.App.Helpers.RelayCommand<PresetViewModel>(p => { if (p is not null) ApplyPreset(p); });
    }

    private void Save()
    {
        WriteToConfig();

        _config.Save(_configPath);
        HotkeysChanged?.Invoke(this, EventArgs.Empty);
        _savedJson = _config.ToJson();
        Dirty = false;
        CommandManager.InvalidateRequerySuggested();
        StatusText = $"Saved to {_configPath}";
    }

    /// <summary>One more knob, up to the most there can be. The same as raising the number on the Hardware page.</summary>
    public ICommand AddKnobCommand => _addKnob ??= new RelayCommand(() => KnobCount++, () => CanAddKnob);
    private ICommand? _addKnob;

    public bool CanAddKnob => KnobCount < AppConfig.MaxKnobCount;

    /// <summary>True when the knob cards are stacked as rows instead of side by side.</summary>
    /// <summary>Where the window was last and how big, or null when it has never been placed.</summary>
    public (double Left, double Top, double Width, double Height, bool Maximized)? SavedWindow =>
        _config is { WindowLeft: { } l, WindowTop: { } t, WindowWidth: { } w, WindowHeight: { } h }
            ? (l, t, w, h, _config.WindowMaximized)
            : null;

    /// <summary>Remembers the window's place and size. A view choice: saved straight away, never an unsaved change.</summary>
    public void SaveWindow(double left, double top, double width, double height, bool maximized)
    {
        if (SavedWindow is { } s && s == (left, top, width, height, maximized)) return;
        SaveViewChoice(c =>
        {
            c.WindowLeft = left;
            c.WindowTop = top;
            c.WindowWidth = width;
            c.WindowHeight = height;
            c.WindowMaximized = maximized;
        });
    }

    /// <summary>The knobs are stacked. Together with <see cref="ColumnsLayout"/> it is the switch above the cards: choosing one sets it.</summary>
    public bool RowsLayout { get => _config.CardLayout == "rows"; set { if (value) SetLayout("rows"); } }

    /// <summary>The knobs are side by side.</summary>
    public bool ColumnsLayout { get => !RowsLayout; set { if (value) SetLayout("columns"); } }

    /// <summary>
    /// Switches between columns and rows. A view choice like this is saved straight away, but on its own:
    /// other changes that are not saved yet stay unsaved.
    /// </summary>
    private void SetLayout(string layout)
    {
        if (_config.CardLayout == layout) return;
        SaveViewChoice(c => c.CardLayout = layout);
        Changed(nameof(RowsLayout), nameof(ColumnsLayout));
    }

    /// <summary>True when the sidebar shows the names next to its icons.</summary>
    public bool SidebarExpanded
    {
        get => _config.SidebarExpanded;
        set
        {
            if (value == _config.SidebarExpanded) return;
            SaveViewChoice(c => c.SidebarExpanded = value);
            Changed(nameof(SidebarExpanded));
        }
    }

    /// <summary>
    /// A view choice (layout, sidebar, skipped firmware) is saved straight away, but on its own: other changes that are not saved
    /// yet stay unsaved.
    /// </summary>
    private void SaveViewChoice(Action<AppConfig> set)
    {
        set(_config);
        try
        {
            AppConfig saved = AppConfig.FromJson(_savedJson);
            set(saved);
            saved.Save(_configPath);
            if (Dirty)
            {
                _savedJson = saved.ToJson();
            }
            else
            {
                _savedJson = StateJson();
                _lastState = _savedJson;
            }
        }
        catch (Exception)
        {
            // could not write the file: the choice still applies now and is saved with the next save
        }
        Dirty = StateJson() != _savedJson;
    }

    /// <summary>Copies everything the user can change into the config, without saving it.</summary>
    private void WriteToConfig()
    {
        for (int i = 0; i < Knobs.Count && i < _config.Knobs.Count; i++)
            Knobs[i].ApplyTo(_config.Knobs[i]);
        _config.HiddenApps = _hidden.Names.ToList();
        _config.KnownApps = _known.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        _config.AppNames = AppNames.All.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToDictionary();
        _config.ReverseKnobOrder = _reverseKnobOrder;
        _config.ShowOverlay = _showOverlay;
        _config.OverlayStyle = _overlayStyle;
        _config.OverlayX = _overlayX;
        _config.OverlayY = _overlayY;
        _config.OverlayHideSeconds = _overlayHide;
        _config.OverlayNeedle = _ovNeedle;
        _config.OverlayNumber = _ovNumber;
        _config.OverlayName = _ovName;
        _config.OverlayShowAll = _ovShowAll;
        _config.OverlayIndicator = _ovIndicator;
        _config.OverlaySound = _ovSound;
        _config.OverlayClickable = _ovClickable;
        _config.OverlayBackground = _ovBackground;
        _config.OverlayScale = _ovScale;
        _config.UiScale = _uiScale;
        _config.ConnectionIndicator = _connIndicator;
        _config.ShowSoundLevels = _showSoundLevels;
        _config.LessPower = _lessPower;
        _config.Logo = _logo.Name;
        _config.OverlayOpacity = _ovOpacity;
        _config.OverlayIndex = _ovIndex;
        _config.CheckForUpdates = _checkUpdates;
        _config.PreviewUpdates = _previewUpdates;
        _config.OverlayTextColor = _ovTextColor;
        _config.OverlayBackgroundColor = _ovBackColor;
        _config.OverlayBarColor = _ovBarColor;
        _config.OverlayHalo = _ovHalo;
        _config.OverlayHaloSize = _ovHaloSize;
        _config.OverlayHaloColor = _ovHaloColor;
        _config.Theme = _mode.Name;
        _config.Accent = _accent.Name;
        _config.AccentCustom = _customHex;
        _config.FontFamily = _font;
        _config.Style = _style.SavedName;
        _config.StyleParts = _style.Changes.ToDictionary();
        _config.Presets = Presets.Select(p => p.ToConfig()).ToList();
    }

    private void Revert()
    {
        string portBefore = _config.SerialPort;
        _config = AppConfig.FromJson(_savedJson);
        _removedKnobs.Clear();   // the saved config brings back its own knobs
        if (_config.SerialPort != portBefore) StartSerial();
        Changed(nameof(SerialPortChoice), nameof(PortText));
        _hidden = new HiddenApps(_config.HiddenApps);
        ReadTheme();
        _reverseKnobOrder = _config.ReverseKnobOrder;
        ReverseKnobOrderRuntime = _reverseKnobOrder;
        _showOverlay = _config.ShowOverlay;
        _overlayStyle = _config.OverlayStyle;
        _overlayX = _config.OverlayX ?? 100;
        _overlayY = _config.OverlayY ?? 100;
        _overlayHide = _config.OverlayHideSeconds;
        _ovNeedle = _config.OverlayNeedle;
        _ovNumber = _config.OverlayNumber;
        _ovName = _config.OverlayName;
        _ovShowAll = _config.OverlayShowAll;
        _ovIndicator = _config.OverlayIndicator;
        _ovSound = _config.OverlaySound;
        _ovClickable = _config.OverlayClickable;
        Changed(nameof(OverlayIndicator));
        Changed(nameof(OverlaySound));
        _ovBackground = _config.OverlayBackground;
        _ovScale = _config.OverlayScale;
        _uiScale = Math.Clamp(_config.UiScale, 75, 150);
        Changed(nameof(UiScale));
        _connIndicator = _config.ConnectionIndicator;
        _showSoundLevels = _config.ShowSoundLevels;
        Changed(nameof(ShowSoundLevels));
        _lessPower = _config.LessPower;
        PowerChanged();
        _ovOpacity = _config.OverlayOpacity;
        Changed(nameof(OverlayOpacity));
        ReadOverlayLook();
        _checkUpdates = _config.CheckForUpdates;
        RevertUpdateChannel();
        Changed(nameof(CheckForUpdates), nameof(OverlayIndex), nameof(OverlayTextColor), nameof(OverlayBackgroundColor), nameof(OverlayBarColor), nameof(OverlayHalo), nameof(OverlayHaloOn), nameof(OverlayHaloSize), nameof(OverlayHaloColor));
        Changed(nameof(OverlayNeedle));
        StyleShown();
        Changed(nameof(OverlayNumber), nameof(OverlayName), nameof(OverlayShowAll), nameof(RowsLayout), nameof(ColumnsLayout), nameof(SidebarExpanded));
        Changed(nameof(OverlayBackground));
        Changed(nameof(CustomAccentHex), nameof(IsCustomAccent), nameof(AccentOptions), nameof(FontName), nameof(FontLabel));
        Changed(nameof(KnobCount), nameof(CanAddKnob), nameof(PinRows));
        _known.Clear();
        foreach (string known in _config.KnownApps) _known.Add(known);
        AppNames.Learn(_config.AppNames);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ReverseKnobOrder)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowOverlay)));
        Changed(nameof(OverlayStyle), nameof(OverlayIsDial), nameof(OverlayHasName));
        Changed(nameof(OverlayX), nameof(OverlayY), nameof(OverlayPosition));
        Changed(nameof(OverlayHideSeconds));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedMode)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedAccent)));
        BuildKnobs();
        BuildPresets();
        RebuildTargets(Array.Empty<string>());
        Dirty = false;
        CommandManager.InvalidateRequerySuggested();
        StatusText = "Changes discarded";
        _ = RefreshAppsAsync();
    }

    private string _targetsSignature = "";

    private readonly DispatcherTimer _presenceTimer = new();

    /// <summary>How often apps are looked for. Going through everything that runs is most of what the app does while nobody uses it.</summary>
    internal TimeSpan PresenceEvery => TimeSpan.FromSeconds(_lessPower ? 10 : 2);

    /// <summary>
    /// Every <see cref="PresenceEvery"/>: which apps are running (closed apps turn red in their bubbles), and whether an app or a
    /// microphone appeared or went, which updates the target lists by itself.
    /// </summary>
    private void StartPresence()
    {
        _presenceTimer.Interval = PresenceEvery;
        var asked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // whose name was looked up, once per start
        _presenceTimer.Tick += async (_, _) =>
        {
            // Online means the app is running at all, not only that it is playing sound right now.
            // Everything is read off the UI thread, so the window never stutters.
            (HashSet<string> running, IReadOnlyList<string> playing, IReadOnlyList<string> mics, Dictionary<string, string> games) = await Task.Run(() =>
            {
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                IReadOnlyList<string> apps = Array.Empty<string>();
                IReadOnlyList<string> microphones = Array.Empty<string>();
                var named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    apps = _mixer.ListApplications();
                    microphones = _mixer.ListMicrophones();
                    set.UnionWith(apps);
                }
                catch (Exception) { /* audio device gone for a moment */ }
                foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcesses())
                {
                    string program = process.ProcessName;
                    set.Add(program);
                    if (apps.Contains(program, StringComparer.OrdinalIgnoreCase) && asked.Add(program)
                        && Services.SteamGames.NameFromPath(Services.SteamGames.FileOf(process.Id)) is { } game) named[program] = game;
                    process.Dispose();
                }
                return (set, apps, microphones, named);
            });
            AppNames.Learn(games);
            AppPresence.Running = running;
            foreach (KnobViewModel knob in Knobs) knob.NotifyPresence();

            string signature = string.Join('|', playing) + "#" + string.Join('|', mics);
            if (signature == _targetsSignature && games.Count == 0) return;
            _targetsSignature = signature;
            RebuildTargets(playing);
            AppsRefreshed?.Invoke(this, EventArgs.Empty);
        };
        _presenceTimer.Start();
    }

    private void Post(Action action) => _dispatcher.BeginInvoke(action);

    public void Dispose()
    {
        _cts.Cancel();
        _work.Writer.TryComplete();
        _serial.Dispose();
        _monitor.Dispose();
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
