using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MavcNg.Audio;

/// <summary>One microphone Windows knows about.</summary>
public sealed record MicInfo(string Id, string Name);

/// <summary>
/// Microphone test. While <see cref="Watch"/> is on (the app's microphone list is open) every connected microphone is
/// opened just to read its loudness, so you can speak and see which one reacts. <see cref="Listen"/> additionally plays a
/// microphone through the default speakers or headphones. Listening is a test, not something to leave on: each
/// microphone switches itself off after <see cref="MaxSeconds"/>, when it goes away, and when the app closes.
/// </summary>
public sealed class MicMonitor : IDisposable
{
    /// <summary>How long a microphone may be listened to before it stops by itself.</summary>
    public const int MaxSeconds = 60;

    private sealed class Channel(MicInfo info)
    {
        public MicInfo Info { get; } = info;
        public WasapiRecorder? Capture;
        public WasapiPlayer? Output;
        public BufferedWaveProvider? Buffer;
        public Timer? Timer;
        public bool Watching;
        public bool Listening;
        public int Bits;
        public volatile bool Closing;
        public LevelMeter Meter { get; } = new();
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, Channel> _channels = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastRaised;
    private MMDeviceEnumerator? _enumerator;

    /// <summary>The loudness of any microphone changed (about ten times a second). Raised on a background thread.</summary>
    public event Action? LevelsChanged;

    /// <summary>A microphone stopped listening by itself; the text says why.</summary>
    public event Action<string>? StoppedByItself;

    private MMDeviceEnumerator Enumerator => _enumerator ??= new MMDeviceEnumerator();

    /// <summary>Every microphone that is connected and switched on in Windows.</summary>
    public IReadOnlyList<MicInfo> List()
    {
        var list = new List<MicInfo>();
        try
        {
            lock (_gate)
            {
                foreach (MMDevice mic in Enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                    using (mic) list.Add(new MicInfo(mic.ID, mic.FriendlyName));
            }
        }
        catch (COMException)
        {
        }
        return list;
    }

    /// <summary>Whether a microphone is being played through the speakers right now.</summary>
    public bool IsListening(string id)
    {
        lock (_gate) return _channels.TryGetValue(id, out Channel? c) && c.Listening;
    }

    /// <summary>True when at least one microphone is being listened to.</summary>
    public bool AnyListening
    {
        get { lock (_gate) return _channels.Values.Any(c => c.Listening); }
    }

    /// <summary>The loudness of a microphone in percent, or 0 when it is not being read.</summary>
    public int LevelPercent(string id)
    {
        lock (_gate) return _channels.TryGetValue(id, out Channel? c) ? c.Meter.Percent(_clock.ElapsedMilliseconds) : 0;
    }

    /// <summary>Starts or stops reading the loudness of every connected microphone. Listening ones keep running.</summary>
    public void Watch(bool on)
    {
        lock (_gate)
        {
            if (on)
            {
                foreach (MicInfo mic in ListUnlocked())
                {
                    Channel c = Get(mic);
                    c.Watching = true;
                    if (c.Capture is null) Open(c);
                }
            }
            else
            {
                foreach (Channel c in _channels.Values.ToList())
                {
                    c.Watching = false;
                    Trim(c);
                }
            }
        }
    }

    /// <summary>Starts or stops playing one microphone. Returns null when it works, otherwise a sentence saying why not.</summary>
    public string? Listen(string id, bool on)
    {
        lock (_gate)
        {
            if (!_channels.TryGetValue(id, out Channel? c))
            {
                if (!on) return null;   // nothing to switch off
                MicInfo? info = ListUnlocked().FirstOrDefault(m => m.Id == id);
                if (info is null) return "That microphone is not connected any more.";
                c = Get(info);
            }
            if (!on)
            {
                StopListening(c);
                Trim(c);
                return null;
            }
            if (c.Listening) return null;
            if (c.Capture is null && Open(c) is { } problem) return problem;
            string? why = StartOutput(c);
            if (why is not null)
            {
                Trim(c);
                return why;
            }
            c.Listening = true;
            c.Timer = new Timer(_ => Expire(c, $"{c.Info.Name} stopped listening after a minute."), null, TimeSpan.FromSeconds(MaxSeconds), Timeout.InfiniteTimeSpan);
            return null;
        }
    }

    /// <summary>Stops listening to everything and gives the devices back.</summary>
    public void StopAll()
    {
        lock (_gate)
        {
            foreach (Channel c in _channels.Values.ToList())
            {
                c.Watching = false;
                StopListening(c);
                Close(c);
            }
            _channels.Clear();
        }
    }

    private IEnumerable<MicInfo> ListUnlocked()
    {
        var list = new List<MicInfo>();
        try
        {
            foreach (MMDevice mic in Enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                using (mic) list.Add(new MicInfo(mic.ID, mic.FriendlyName));
        }
        catch (COMException)
        {
        }
        return list;
    }

    private Channel Get(MicInfo info)
    {
        if (!_channels.TryGetValue(info.Id, out Channel? c)) _channels[info.Id] = c = new Channel(info);
        return c;
    }

    /// <summary>Opens the microphone to read it. Returns null on success, otherwise why not.</summary>
    private string? Open(Channel c)
    {
        try
        {
            using MMDevice device = Enumerator.GetDevice(c.Info.Id);
            c.Capture = new WasapiRecorderBuilder().WithDevice(device).WithPollingSync().WithBufferLength(40).Build();
            WaveFormat format = c.Capture.WaveFormat.AsStandardWaveFormat();
            c.Bits = format.BitsPerSample;
            if (format.Channels is < 1 or > 2 || c.Bits is not (16 or 32))
            {
                Close(c);
                return $"{c.Info.Name} has a format that cannot be listened to.";
            }
            c.Buffer = new BufferedWaveProvider(format, TimeSpan.FromMilliseconds(400)) { DiscardOnBufferOverflow = true };
            c.Capture.DataAvailable += (data, _, _, _) => OnData(c, data);
            // Not handled on the capture thread itself: closing a microphone waits for that thread while holding the lock.
            WasapiRecorder capture = c.Capture;
            capture.RecordingStopped += (_, _) => { if (!c.Closing) ThreadPool.QueueUserWorkItem(_ => Expire(c, $"{c.Info.Name} went away.", capture)); };
            c.Capture.StartRecording();
            return null;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        {
            Close(c);
            return $"Could not open {c.Info.Name}.";
        }
    }

    private string? StartOutput(Channel c)
    {
        try
        {
            using MMDevice speakers = Enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            ISampleProvider samples = c.Buffer!.ToSampleProvider();
            if (samples.WaveFormat.Channels == 1) samples = new MonoToStereoSampleProvider(samples);
            int rate;
            using (AudioClient client = speakers.CreateAudioClient()) rate = client.MixFormat.SampleRate;
            if (rate != samples.WaveFormat.SampleRate) samples = new WdlResamplingSampleProvider(samples, rate);
            c.Output = new WasapiPlayerBuilder().WithDevice(speakers).WithPollingSync().WithLatency(60).Build();
            c.Output.Init(samples.ToWaveProvider());
            c.Output.Play();
            return null;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        {
            c.Output?.Dispose();
            c.Output = null;
            return "There is no speaker or headphone to listen with.";
        }
    }

    private void StopListening(Channel c)
    {
        c.Listening = false;
        c.Timer?.Dispose();
        c.Timer = null;
        if (c.Output is not null)
        {
            try { c.Output.Stop(); } catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
            c.Output.Dispose();
            c.Output = null;
        }
    }

    /// <summary>Closes a microphone that is neither being watched nor listened to.</summary>
    private void Trim(Channel c)
    {
        if (c.Watching || c.Listening) return;
        Close(c);
        _channels.Remove(c.Info.Id);
    }

    private static void Close(Channel c)
    {
        c.Closing = true;
        if (c.Capture is not null)
        {
            try { c.Capture.StopRecording(); } catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
            c.Capture.Dispose();
            c.Capture = null;
        }
        c.Buffer = null;
        c.Meter.Clear();
        c.Closing = false;
    }

    /// <summary>
    /// A microphone ended listening by itself: the time is up, or it went away (<paramref name="gone"/> is then what was
    /// reading it). One that went away is closed, so the next click opens it again instead of playing silence.
    /// </summary>
    private void Expire(Channel c, string why, WasapiRecorder? gone = null)
    {
        bool wasListening;
        lock (_gate)
        {
            if (c.Closing || (!c.Listening && !c.Watching)) return;
            if (gone is not null && !ReferenceEquals(gone, c.Capture)) return;   // opened again meanwhile
            wasListening = c.Listening;
            StopListening(c);
            if (gone is not null) Close(c);
            Trim(c);
        }
        if (wasListening) StoppedByItself?.Invoke(why);
    }

    private void OnData(Channel c, ReadOnlySpan<byte> data)
    {
        BufferedWaveProvider? buffer = c.Buffer;
        if (buffer is null) return;
        if (c.Listening) buffer.AddSamples(data);
        long now = _clock.ElapsedMilliseconds;
        c.Meter.Set(PeakOf(data, c.Bits), now);
        if (now - Interlocked.Read(ref _lastRaised) >= 100)
        {
            Interlocked.Exchange(ref _lastRaised, now);
            LevelsChanged?.Invoke();
        }
    }

    /// <summary>The loudest sample in the data as 0..1, for 16-bit whole numbers or 32-bit floats.</summary>
    public static float PeakOf(ReadOnlySpan<byte> data, int bitsPerSample)
    {
        float peak = 0;
        if (bitsPerSample == 16)
        {
            foreach (short v in MemoryMarshal.Cast<byte, short>(data)) peak = Math.Max(peak, Math.Abs((int)v) / 32768f);
        }
        else if (bitsPerSample == 32)
        {
            foreach (float v in MemoryMarshal.Cast<byte, float>(data))
                if (!float.IsNaN(v)) peak = Math.Max(peak, Math.Abs(v));
        }
        return Math.Min(peak, 1f);
    }

    public void Dispose()
    {
        StopAll();
        _enumerator?.Dispose();
        _enumerator = null;
    }
}
