using MavcNg.Core;

namespace MavcNg.Tests.Core;

public class MenuOrderTests
{
    [Fact]
    public void NamesAreSortedByLetterAndNumber()
    {
        string[] sorted = ["COM3", "COM10", "discord", "Firefox", "Microphone 2", "Microphone 11"];
        Assert.Equal(sorted, sorted.Reverse().OrderBy(n => n, MenuOrder.Names));
    }
}
