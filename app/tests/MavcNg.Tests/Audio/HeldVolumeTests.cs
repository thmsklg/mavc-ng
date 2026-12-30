using MavcNg.Audio;
using Xunit;

namespace MavcNg.Tests.Audio;

public class HeldVolumeTests
{
    /// <summary>A pretend microphone that fails like a real one when it is used after it was closed.</summary>
    private sealed class Device
    {
        public volatile float Level = 0.5f;
        public volatile bool Mute;
        public volatile bool Closed;
        public int TouchedAfterClosing;

        public HeldVolume Hold() => new(
            () => { Check(); return (Level, Mute); },
            (level, mute) => { Check(); if (mute) Mute = true; else Level = level; },
            () => Closed = true);

        private void Check()
        {
            if (!Closed) return;
            Interlocked.Increment(ref TouchedAfterClosing);
            throw new ObjectDisposedException("microphone");
        }
    }

    [Fact]
    public void AnotherProgramsChangeIsUndone()
    {
        var device = new Device();
        using HeldVolume held = device.Hold();
        held.Want(0.8f, mute: false, keep: true);
        Assert.True(held.PutBack());
        Assert.Equal(0.8f, device.Level);
        Assert.False(held.PutBack());
    }

    [Fact]
    public void ALateReportPutsBackTheNewestLevelNotAnOldOne()
    {
        var device = new Device();
        using HeldVolume held = device.Hold();
        held.Want(0.3f, false, true);
        held.Want(0.7f, false, true);   // the slider moved on before Windows' report was handled
        held.PutBack();
        Assert.Equal(0.7f, device.Level);
    }

    [Fact]
    public void NothingIsUndoneWhenTheKnobDoesNotKeepTheLevel()
    {
        var device = new Device();
        using HeldVolume held = device.Hold();
        held.Want(0.8f, false, keep: false);
        Assert.False(held.PutBack());
        Assert.Equal(0.5f, device.Level);
    }

    [Fact]
    public void MutingByHandStaysAndAKnobAtZeroStaysMuted()
    {
        var device = new Device { Mute = true };
        using HeldVolume held = device.Hold();
        held.Want(0.5f, mute: false, keep: true);
        Assert.False(held.PutBack());
        Assert.True(device.Mute);
        device.Mute = false;
        held.Want(0f, mute: true, keep: true);
        Assert.True(held.PutBack());
        Assert.True(device.Mute);
    }

    [Fact]
    public void AMicrophoneThatWentAwayIsNotAnError()
    {
        var device = new Device();
        HeldVolume held = device.Hold();
        held.Want(0.8f, false, true);
        device.Closed = true;
        Assert.False(held.PutBack());
    }

    /// <summary>The crash of 30 December 2026: a report was still being handled while the app let the microphone go.</summary>
    [Fact]
    public async Task ReportsThatArriveWhileTheMicrophoneIsLetGoNeverTouchIt()
    {
        for (int round = 0; round < 200; round++)
        {
            var device = new Device();
            HeldVolume held = device.Hold();
            held.Want(0.8f, false, true);
            Task[] reports = Enumerable.Range(0, 4).Select(_ => Task.Run(() => { for (int i = 0; i < 20; i++) { device.Level = 0.1f; held.PutBack(); } })).ToArray();
            held.Dispose();
            await Task.WhenAll(reports);
            Assert.Equal(0, device.TouchedAfterClosing);
        }
    }
}
