using System.IO;
using System.IO.Ports;
using MavcNg.Core.Protocol;

namespace MavcNg.App.Services;

/// <summary>
/// Owns the serial connection to the knob box. Reads on a background thread, decodes frames,
/// and reconnects when the board is unplugged. With port "auto" it looks for the board itself.
/// </summary>
public sealed class SerialService : IDisposable
{
    public const string AutoPort = "auto";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    private readonly string _configuredPort;
    private readonly int _baudRate;
    private FrameParser _parser = new();   // a new one for every connection
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _thread;

    public SerialService(string port, int baudRate)
    {
        _configuredPort = port;
        _baudRate = baudRate;
        _thread = new Thread(Run) { IsBackground = true, Name = "SerialReader" };
    }

    /// <summary>Raised on the reader thread for every valid frame.</summary>
    public event Action<KnobFrame>? FrameReceived;

    /// <summary>Raised on the reader thread: status text and whether the board is connected.</summary>
    public event Action<string, bool>? StatusChanged;

    /// <summary>Raised on the reader thread with the protocol version the firmware reports ("V,1#" gives "1").</summary>
    public event Action<string>? VersionReceived;

    /// <summary>Raised on the reader thread with the pin of each knob, in knob order, when the firmware reports its pin map ("W,36,39#").</summary>
    public event Action<IReadOnlyList<int>>? PinsReceived;

    /// <summary>Raised on the reader thread with the live position (percent) of every pin a knob can use, while a scan is on ("R,36:54,39:0#").</summary>
    public event Action<IReadOnlyList<(int Pin, int Percent)>>? PinReadingsReceived;

    /// <summary>Raised on the reader thread when the firmware reports how the box is wired ("T,0,1,Standard,D1 mini#").</summary>
    public event Action<MavcNg.Core.Knobs.BoardWiring>? WiringReceived;

    private readonly System.Text.StringBuilder _identity = new();

    private volatile SerialPort? _open;

    /// <summary>The port the board is connected on right now, or null while disconnected.</summary>
    public string? ConnectedPort => _open?.PortName;

    public void Start() => _thread.Start();

    /// <summary>Asks a connected board to send every knob's position again. Does nothing while disconnected.</summary>
    public void RequestPositions()
    {
        try { _open?.Write("?#"); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            // the board went away; the reader reconnects and asks again
        }
    }

    /// <summary>Tells a connected board which pin each knob is on. The board stores it and answers with the map it uses.</summary>
    public void SendPins(IReadOnlyList<int> pins)
    {
        try { _open?.Write(MavcNg.Core.Knobs.PinMap.Format(pins)); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            // the board went away; the pins show again when it reconnects
        }
    }

    /// <summary>Tells a connected board how its knobs are wired. The board stores it and answers with the wiring and the pins it uses.</summary>
    public void SendWiring(int wiring)
    {
        try { _open?.Write(MavcNg.Core.Knobs.BoardWiring.Format(wiring)); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            // the board went away; the wiring shows again when it reconnects
        }
    }

    /// <summary>
    /// Starts or stops the live pin readings. The board stops them by itself a few seconds after the last request, so
    /// a scan is asked for again every second while it is wanted.
    /// </summary>
    public void ScanPins(bool on)
    {
        try { _open?.Write(on ? "S,1#" : "S,0#"); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            // the board went away
        }
    }

    /// <summary>Why a port could not be opened, in words that say what to do, instead of the Windows error text.</summary>
    public static string WhyNot(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "another program is using it",
        FileNotFoundException => "it is not plugged in",
        _ => ex.Message.TrimEnd('.'),
    };

    private void Run()
    {
        while (!_cts.IsCancellationRequested)
        {
            string? port = null;
            try
            {
                port = _configuredPort == AutoPort ? FindBoard() : _configuredPort;
                if (port is null)
                {
                    StatusChanged?.Invoke("Knob box not found. Plug it in, or choose its port in Settings > Hardware.", false);
                }
                else
                {
                    using var serial = Open(port, _baudRate);
                    StatusChanged?.Invoke($"Connected to {port}", true);
                    // Ask the board to send every knob's current position, so the app starts in sync.
                    serial.Write("?#");
                    _open = serial;
                    try { ReadUntilClosed(serial); }
                    finally { _open = null; }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {
                StatusChanged?.Invoke($"Waiting for {port ?? "the knob box"} ({WhyNot(ex)})", false);
            }

            _cts.Token.WaitHandle.WaitOne(RetryDelay);
        }
    }

    private static SerialPort Open(string port, int baud)
    {
        var serial = new SerialPort(port, baud) { NewLine = "#", ReadTimeout = 500 };
        serial.Open();
        return serial;
    }

    private volatile bool _identified;

    private void ReadUntilClosed(SerialPort serial)
    {
        // Opening the port can restart the board, and a query sent while it boots is lost. Ask again until it answers.
        _identified = false;
        _parser = new FrameParser();
        var lastAsk = DateTime.UtcNow;
        int asks = 1;
        while (serial.IsOpen && !_cts.IsCancellationRequested)
        {
            try
            {
                if (!_identified && asks < 5 && DateTime.UtcNow - lastAsk > TimeSpan.FromMilliseconds(700))
                {
                    serial.Write("?#");
                    lastAsk = DateTime.UtcNow;
                    asks++;
                }
                // Never answered: not our firmware, which would send percent as the original MAVC did.
                else if (!_identified && asks >= 5 && DateTime.UtcNow - lastAsk > TimeSpan.FromMilliseconds(700))
                    _parser.AssumePercent();
                string chunk = serial.ReadExisting();
                if (chunk.Length == 0)
                {
                    Thread.Sleep(5);
                    continue;
                }
                foreach (KnobFrame frame in _parser.Feed(chunk))
                    FrameReceived?.Invoke(frame);
                ReadIdentity(chunk);
            }
            catch (TimeoutException)
            {
                // no data within the timeout window; keep reading
            }
        }
    }

    /// <summary>
    /// Picks the identity reply "V,&lt;version&gt;#", the wiring "T,...#", the pin map "W,&lt;pin&gt;,&lt;pin&gt;...#" and the live pin readings
    /// "R,&lt;pin&gt;:&lt;percent&gt;,...#" out of the stream. Knob frames never start with V, T, W or R.
    /// </summary>
    private void ReadIdentity(string chunk)
    {
        _identity.Append(chunk);
        string text = _identity.ToString();
        int consumed = 0;   // what has been read; a frame that is still arriving stays in the buffer
        foreach (string prefix in new[] { "V,", "T,", "W,", "R," })
        {
            int start = text.LastIndexOf(prefix, StringComparison.Ordinal);
            if (start < 0) continue;
            int end = text.IndexOf('#', start);
            if (end <= start) continue;
            consumed = Math.Max(consumed, end + 1);
            if (prefix == "V,")
            {
                _identified = true;
                VersionReceived?.Invoke(text[(start + 2)..end]);
            }
            else if (prefix == "T,")
            {
                if (MavcNg.Core.Knobs.BoardWiring.TryParse(text[start..end], out var wiring)) WiringReceived?.Invoke(wiring);
            }
            else if (prefix == "W,")
            {
                if (MavcNg.Core.Knobs.PinMap.TryParse(text[start..end], out int[] pins)) PinsReceived?.Invoke(pins);
            }
            else if (MavcNg.Core.Knobs.PinMap.TryParseReadings(text[start..end], out var readings))
                PinReadingsReceived?.Invoke(readings);
        }
        if (consumed > 0) { _identity.Remove(0, consumed); return; }
        if (_identity.Length > 160) _identity.Remove(0, _identity.Length - 80);
    }

    /// <summary>
    /// Asks every COM port for its identity. The MAVC-NG firmware answers "?#" with "V,<version>#".
    /// Returns the first port that answers, or null when none does.
    /// </summary>
    public string? FindBoard()
    {
        foreach (string name in SerialPort.GetPortNames().OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            if (Identify(name)) return name;
        }
        return null;
    }

    private bool Identify(string port)
    {
        try
        {
            using var serial = Open(port, _baudRate);
            serial.DiscardInBuffer();
            // Opening can restart the board; a query sent while it boots is lost, so ask a few times.
            var reply = new System.Text.StringBuilder();
            var end = DateTime.UtcNow.AddMilliseconds(2000);
            var nextAsk = DateTime.UtcNow;
            while (DateTime.UtcNow < end)
            {
                if (DateTime.UtcNow >= nextAsk)
                {
                    serial.Write("?#");
                    nextAsk = DateTime.UtcNow.AddMilliseconds(500);
                }
                try { reply.Append(serial.ReadExisting()); } catch (TimeoutException) { }
                if (reply.ToString().Contains("V,")) return true;
                Thread.Sleep(10);
            }
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;  // port busy or not present; try the next one
        }
    }

    public static IReadOnlyList<string> AvailablePorts() => SerialPort.GetPortNames().OrderBy(p => p).ToList();

    /// <summary>
    /// What each COM port is, by the name Windows shows in Device Manager (for example "Silicon Labs CP210x USB to UART
    /// Bridge"), read from the registry. A port without a name is left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> PortNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using Microsoft.Win32.RegistryKey? enumRoot = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum");
            if (enumRoot is null) return names;
            foreach (string bus in enumRoot.GetSubKeyNames())
            {
                using var busKey = enumRoot.OpenSubKey(bus);
                foreach (string device in busKey?.GetSubKeyNames() ?? Array.Empty<string>())
                {
                    using var deviceKey = busKey!.OpenSubKey(device);
                    foreach (string instance in deviceKey?.GetSubKeyNames() ?? Array.Empty<string>())
                    {
                        using var instanceKey = deviceKey!.OpenSubKey(instance);
                        using var parameters = instanceKey?.OpenSubKey("Device Parameters");
                        if (parameters?.GetValue("PortName") is not string port || port.Length == 0) continue;
                        string? friendly = instanceKey!.GetValue("FriendlyName") as string ?? instanceKey.GetValue("DeviceDesc") as string;
                        if (string.IsNullOrWhiteSpace(friendly)) continue;
                        // DeviceDesc looks like "@oem12.inf,%name%;Silicon Labs ..."; the readable part follows the last ";".
                        friendly = friendly[(friendly.LastIndexOf(';') + 1)..];
                        int open = friendly.LastIndexOf(" (COM", StringComparison.OrdinalIgnoreCase);
                        if (open > 0) friendly = friendly[..open];
                        names[port] = friendly.Trim();
                    }
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // names are a convenience; the port list still works without them
        }
        return names;
    }

    private bool _disposed;

    /// <summary>Stops reading and closes the port. Safe to call more than once (flashing closes it early).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        if (_thread.IsAlive)
            _thread.Join(TimeSpan.FromSeconds(2));
        _cts.Dispose();
    }
}
