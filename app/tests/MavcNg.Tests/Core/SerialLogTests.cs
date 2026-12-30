using MavcNg.Core.Protocol;
using Xunit;

namespace MavcNg.Tests.Core;

public class SerialLogTests
{
    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    [Fact]
    public void ShowsEachMessageAsItCameTheNewestFirst()
    {
        var log = new SerialLog();
        log.Add("V,4#a,23");
        log.Add("14#b,0#");
        Assert.Equal(Lines("b,0#", "a,2314#", "V,4#"), log.Text);
    }

    [Fact]
    public void LineBreaksEndAMessageToo()
    {
        var log = new SerialLog();
        log.Add("ets Jul 29 2019\r\nrst:0x1\n");
        Assert.Equal(Lines("rst:0x1", "ets Jul 29 2019"), log.Text);
    }

    [Fact]
    public void KeepsOnlyTheLastMessages()
    {
        var log = new SerialLog();
        for (int i = 0; i <= SerialLog.MaxLines; i++) log.Add($"a,{i}#");
        string[] lines = log.Text.Split(Environment.NewLine);
        Assert.Equal(SerialLog.MaxLines, lines.Length);
        Assert.Equal($"a,{SerialLog.MaxLines}#", lines[0]);
        Assert.Equal("a,1#", lines[^1]);
    }

    [Fact]
    public void ReportsAChangeOnce()
    {
        var log = new SerialLog();
        Assert.False(log.TakeChanged());
        log.Add("a,1#");
        Assert.True(log.TakeChanged());
        Assert.False(log.TakeChanged());
        log.Clear();
        Assert.True(log.TakeChanged());
        Assert.Equal("", log.Text);
    }
}
