using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MavcNg.Audio;

/// <summary>
/// Plays the default communications microphone through the default speakers or headphones, so you can hear what others
/// hear without opening the Windows sound settings. It is a test, not something to leave on: it switches itself off
/// after <see cref="MaxSeconds"/>, when the microphone goes away, and when the app closes.
/// </summary>
public sealed class MicMonitor : IDisposable
{
    /// <summary>How long it may run before it stops by itself.</summary>
    public const int MaxSeconds = 60;

    private readonly object _gate = new();
    private MMDeviceEnumerator? _enumerator;
    private WasapiCapture? _capture;
    private WasapiOut? _output;
    private BufferedWaveProvider? _buffer;
    private Timer? _timer;
    private int _bits;
    private int _levelTick;

    /// <summary>Whether it is playing now.</summary>
    public bool Running { get; private set; }

    /// <summary>The microphone's loudness as 0..1, about ten times a second while running. Raised on a background thread.</summary>
    public event Action<float>? Level;

    /// <summary>It stopped by itself; the text says why ("It switched off after a minute").</summary>
    public event Action<string>? StoppedByItself;

    /// <summary>Starts playing. Returns null when it works, otherwise a sentence saying why it could not.</summary>
    public string? Start()
    {
        lock (_gate)
        {
            if (Running) return null;
            try
            {
                _enumerator = new MMDeviceEnumerator();
                using MMDevice mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                using MMDevice speakers = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

                _capture = new WasapiCapture(mic, useEventSync: false, audioBufferMillisecondsLength: 40);
                WaveFormat format = _capture.WaveFormat;
                _bits = format.BitsPerSample;
                if (format.Channels is < 1 or > 2 || _bits is not (16 or 32))
                {
                    Cleanup();
                    return "This microphone's format is not supported for listening.";
                }

                _buffer = new BufferedWaveProvider(format) { BufferDuration = TimeSpan.FromMilliseconds(400), DiscardOnBufferOverflow = true };
                ISampleProvider samples = _buffer.ToSampleProvider();
                if (format.Channels == 1) samples = new MonoToStereoSampleProvider(samples);
                WaveFormat outFormat = speakers.AudioClient.MixFormat;
                if (outFormat.SampleRate != samples.WaveFormat.SampleRate) samples = new WdlResamplingSampleProvider(samples, outFormat.SampleRate);

                _output = new WasapiOut(speakers, AudioClientShareMode.Shared, useEventSync: false, latency: 60);
                _output.Init(samples.ToWaveProvider());

                _capture.DataAvailable += OnData;
                _capture.RecordingStopped += OnRecordingStopped;
                _capture.StartRecording();
                _output.Play();
                Running = true;
                _timer = new Timer(_ => StopByItself("It switched itself off after a minute."), null, TimeSpan.FromSeconds(MaxSeconds), Timeout.InfiniteTimeSpan);
                return null;
            }
            catch (COMException)
            {
                Cleanup();
                return "There is no microphone or speaker to listen with.";
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
            {
                Cleanup();
                return "Could not start listening: " + ex.Message;
            }
        }
    }

    /// <summary>Stops playing and gives the devices back. Safe to call at any time, also when it is not running.</summary>
    public void Stop()
    {
        lock (_gate) Cleanup();
    }

    private void StopByItself(string why)
    {
        bool wasRunning;
        lock (_gate)
        {
            wasRunning = Running;
            Cleanup();
        }
        if (wasRunning) StoppedByItself?.Invoke(why);
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        // The microphone was unplugged or taken away: nothing more will arrive, so end the test.
        if (Running) StopByItself("The microphone went away, so listening stopped.");
    }

    private void OnData(object? sender, WaveInEventArgs e)
    {
        BufferedWaveProvider? buffer = _buffer;
        if (buffer is null || !Running) return;
        buffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
        if (++_levelTick % 3 == 0) Level?.Invoke(PeakOf(e.Buffer, e.BytesRecorded, _bits));
    }

    /// <summary>The loudest sample in the data as 0..1, for 16-bit whole numbers or 32-bit floats.</summary>
    public static float PeakOf(byte[] data, int count, int bitsPerSample)
    {
        float peak = 0;
        if (bitsPerSample == 16)
        {
            for (int i = 0; i + 1 < count; i += 2)
                peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(data, i)) / 32768f);
        }
        else if (bitsPerSample == 32)
        {
            for (int i = 0; i + 3 < count; i += 4)
            {
                float v = Math.Abs(BitConverter.ToSingle(data, i));
                if (!float.IsNaN(v)) peak = Math.Max(peak, v);
            }
        }
        return Math.Min(peak, 1f);
    }

    private void Cleanup()
    {
        Running = false;
        _timer?.Dispose();
        _timer = null;
        if (_capture is not null)
        {
            _capture.DataAvailable -= OnData;
            _capture.RecordingStopped -= OnRecordingStopped;
            try { _capture.StopRecording(); } catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
            _capture.Dispose();
            _capture = null;
        }
        if (_output is not null)
        {
            try { _output.Stop(); } catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
            _output.Dispose();
            _output = null;
        }
        _buffer = null;
        _enumerator?.Dispose();
        _enumerator = null;
    }

    public void Dispose() => Stop();
}
