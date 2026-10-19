using System.IO;
using System.IO.Ports;
using MavcNg.Core.Protocol;

namespace MavcNg.App.Services;

/// <summary>
/// Owns the serial connection to the knob box. Reads on a background thread, decodes frames,
/// and reconnects automatically when the device is unplugged or not yet connected.
/// </summary>
public sealed class SerialService : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    private readonly string _portName;
    private readonly int _baudRate;
    private readonly FrameParser _parser = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _thread;

    public SerialService(string portName, int baudRate)
    {
        _portName = portName;
        _baudRate = baudRate;
        _thread = new Thread(Run) { IsBackground = true, Name = "SerialReader" };
    }

    /// <summary>Raised on the reader thread for every valid frame.</summary>
    public event Action<KnobFrame>? FrameReceived;

    /// <summary>Raised on the reader thread whenever the connection state changes.</summary>
    public event Action<string>? StatusChanged;

    public void Start() => _thread.Start();

    private void Run()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                using var port = new SerialPort(_portName, _baudRate) { NewLine = "#", ReadTimeout = 500 };
                port.Open();
                StatusChanged?.Invoke($"Connected to {_portName}");

                while (port.IsOpen && !_cts.IsCancellationRequested)
                {
                    try
                    {
                        string chunk = port.ReadExisting();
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
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                StatusChanged?.Invoke($"Waiting for {_portName} ({ex.GetType().Name})");
            }

            _cts.Token.WaitHandle.WaitOne(RetryDelay);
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
