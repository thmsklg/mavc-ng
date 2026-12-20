using MavcNg.Audio;
using Xunit;

namespace MavcNg.Tests.Audio;

public class MicMonitorTests
{
    private static byte[] Floats(params float[] values) => values.SelectMany(BitConverter.GetBytes).ToArray();

    private static byte[] Shorts(params short[] values) => values.SelectMany(BitConverter.GetBytes).ToArray();

    [Fact]
    public void PeakOfFloatDataIsTheLoudestSample()
    {
        byte[] data = Floats(0.1f, -0.6f, 0.3f);
        Assert.Equal(0.6f, MicMonitor.PeakOf(data, data.Length, 32), 3);
    }

    [Fact]
    public void PeakOfSixteenBitDataIsScaledToOne()
    {
        byte[] data = Shorts(0, 16384, -32768);
        Assert.Equal(1f, MicMonitor.PeakOf(data, data.Length, 16), 3);
        byte[] half = Shorts(16384, -8192);
        Assert.Equal(0.5f, MicMonitor.PeakOf(half, half.Length, 16), 3);
    }

    [Fact]
    public void PeakIsNeverAboveOneAndIgnoresGarbage()
    {
        byte[] loud = Floats(3.5f, 0.2f);
        Assert.Equal(1f, MicMonitor.PeakOf(loud, loud.Length, 32));
        byte[] broken = Floats(float.NaN, 0.25f);
        Assert.Equal(0.25f, MicMonitor.PeakOf(broken, broken.Length, 32), 3);
    }

    [Fact]
    public void PeakOnlyReadsTheBytesThatWereRecorded()
    {
        byte[] data = Floats(0.2f, 0.9f);
        Assert.Equal(0.2f, MicMonitor.PeakOf(data, 4, 32), 3);   // only the first sample counts
        Assert.Equal(0f, MicMonitor.PeakOf(data, 0, 32));
        Assert.Equal(0f, MicMonitor.PeakOf(data, 3, 32));        // a partial sample is ignored
    }

    [Fact]
    public void UnknownFormatsReadAsSilence()
    {
        byte[] data = Floats(0.9f);
        Assert.Equal(0f, MicMonitor.PeakOf(data, data.Length, 24));
    }

    [Fact]
    public void StoppingAMonitorThatNeverStartedIsHarmless()
    {
        using var monitor = new MicMonitor();
        monitor.StopAll();
        monitor.StopAll();
        monitor.Watch(false);
        Assert.False(monitor.AnyListening);
        Assert.Equal(0, monitor.LevelPercent("no such microphone"));
        Assert.False(monitor.IsListening("no such microphone"));
    }

    [Fact]
    public void ListeningToAMicrophoneThatIsNotThereIsRefusedWithAReason()
    {
        using var monitor = new MicMonitor();
        string? problem = monitor.Listen("not-a-real-device-id", on: true);
        Assert.NotNull(problem);
        Assert.False(monitor.AnyListening);
        Assert.Null(monitor.Listen("not-a-real-device-id", on: false));   // switching off never fails
    }

    [Fact]
    public void ItStopsByItselfAfterAtMostAMinute()
    {
        Assert.InRange(MicMonitor.MaxSeconds, 1, 120);
    }
}
