using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using System.Windows.Input;
using System.Windows.Threading;
using MavcNg.App.Helpers;
using MavcNg.App.Services;
using MavcNg.Audio;
using MavcNg.Core.Config;
using MavcNg.Core.Knobs;
using MavcNg.Core.Protocol;

namespace MavcNg.App.ViewModels;

/// <summary>
/// Connects the serial frames to the audio mixer. Frames are queued and applied on one worker
/// thread, so a slow audio call never blocks the serial reader, and only the newest value per knob matters.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly AppConfig _config;
    private readonly string _configPath;
    private readonly AudioMixer _mixer = new();
    private readonly SerialService _serial;
    private readonly Channel<KnobFrame> _frames = Channel.CreateUnbounded<KnobFrame>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _cts = new();
    private string _statusText = "Starting...";
    private string? _configError;

    public MainViewModel(Dispatcher dispatcher, string? configPath = null)
    {
        _dispatcher = dispatcher;
        _configPath = configPath ?? AppConfig.DefaultPath;
        _config = AppConfig.Load(_configPath, out _configError);

        foreach (var knob in _config.Knobs.Take(AppConfig.DefaultKnobCount).Select((s, i) => (s, i)))
            Knobs.Add(new KnobViewModel(knob.i, knob.s));

        Targets.Add(KnobTarget.None);
        Targets.Add(KnobTarget.Master);

        RefreshAppsCommand = new RelayCommand(() => _ = RefreshAppsAsync());
        SaveCommand = new RelayCommand(Save);

        _serial = new SerialService(_config.SerialPort, _config.BaudRate);
        _serial.FrameReceived += frame => _frames.Writer.TryWrite(frame);
        _serial.StatusChanged += status => Post(() => StatusText = status);

        _ = Task.Run(ProcessFramesAsync);
        _serial.Start();
        _ = RefreshAppsAsync();

        if (!string.IsNullOrEmpty(_configError))
            StatusText = $"Config could not be read, using defaults ({_configError})";
    }

    public ObservableCollection<KnobViewModel> Knobs { get; } = new();

    public ObservableCollection<KnobTarget> Targets { get; } = new();

    public ICommand RefreshAppsCommand { get; }

    public ICommand SaveCommand { get; }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public string PortText => $"{_config.SerialPort} @ {_config.BaudRate}";

    /// <summary>Reads the knob-box frames and applies them to the mixer.</summary>
    private async Task ProcessFramesAsync()
    {
        await foreach (KnobFrame frame in _frames.Reader.ReadAllAsync(_cts.Token))
        {
            Post(() =>
            {
                if (frame.KnobIndex < Knobs.Count)
                    Knobs[frame.KnobIndex].Raw = frame.Value;
            });

            if (frame.KnobIndex >= Knobs.Count)
                continue;

            KnobViewModel knob = Knobs[frame.KnobIndex];
            float level = KnobMath.ToVolume(frame.Value, knob.Reverse);
            KnobTarget target = knob.SelectedTarget;
            try
            {
                _mixer.Apply(target, level);
            }
            catch (Exception ex)
            {
                Post(() => StatusText = $"Audio error: {ex.Message}");
            }
        }
    }

    private async Task RefreshAppsAsync()
    {
        IReadOnlyList<string> apps = await Task.Run(() =>
        {
            try
            {
                return _mixer.ListApplications();
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        });

        Post(() =>
        {
            // Keep the entries that are needed by saved settings, even if the app is not running right now.
            var wanted = new HashSet<KnobTarget>(Knobs.Select(k => k.SelectedTarget));
            var keep = Targets.Where(t => t.Kind != TargetKind.Application).ToList();
            Targets.Clear();
            foreach (var t in keep)
                Targets.Add(t);
            foreach (string app in apps.Concat(wanted.Where(t => t.Kind == TargetKind.Application).Select(t => t.Name)).Distinct())
                Targets.Add(KnobTarget.ForApplication(app));
        });
    }

    private void Post(Action action) => _dispatcher.BeginInvoke(action);

    private void Save()
    {
        for (int i = 0; i < Knobs.Count && i < _config.Knobs.Count; i++)
            Knobs[i].ApplyTo(_config.Knobs[i]);

        _config.Save(_configPath);
        StatusText = $"Saved to {_configPath}";
    }

    public void Dispose()
    {
        _cts.Cancel();
        _frames.Writer.TryComplete();
        _serial.Dispose();
        _mixer.Dispose();
        _cts.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
