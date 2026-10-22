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
    private readonly FrameParser _parser = new();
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

    public void Start() => _thread.Start();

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
                    StatusChanged?.Invoke("Board not found. Plug it in, or set the port in config.json.", false);
                }
                else
                {
                    using var serial = Open(port, _baudRate);
                    StatusChanged?.Invoke($"Connected to {port}", true);
                    // Ask the board to send every knob's current position, so the app starts in sync.
                    serial.Write("?#");
                    ReadUntilClosed(serial);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {
                StatusChanged?.Invoke($"Waiting for {port ?? "board"} ({ex.Message})", false);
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

    private void ReadUntilClosed(SerialPort serial)
    {
        while (serial.IsOpen && !_cts.IsCancellationRequested)
        {
            try
            {
                string chunk = serial.ReadExisting();
                if (chunk.Length == 0)
                {
                    Thread.Sleep(5);
                    continue;
                }
                foreach (KnobFrame frame in _parser.Feed(chunk))
                    FrameReceived?.Invoke(frame);
            }
            catch (TimeoutException)
            {
                // no data within the timeout window; keep reading
            }
        }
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
            serial.Write("?#");
            var reply = new System.Text.StringBuilder();
            var end = DateTime.UtcNow.AddMilliseconds(800);
            while (DateTime.UtcNow < end)
            {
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

    public void Dispose()
    {
        _cts.Cancel();
        if (_thread.IsAlive)
            _thread.Join(TimeSpan.FromSeconds(2));
        _cts.Dispose();
    }
}
