using System.Text;
using MavcNg.Core.Protocol;

namespace MavcNg.Tests.Core;

public class FirmwareVersionTests
{
    [Theory]
    [InlineData("\u00e9\0?#\0V,4#\0more", 4)]
    [InlineData("\0V,12#\0", 12)]
    [InlineData("no reply in here V,# W,36#", null)]
    public void TheVersionIsReadFromTheImage(string image, int? version) =>
        Assert.Equal(version, FirmwareVersion.InImage(Encoding.Latin1.GetBytes(image)));

    [Theory]
    [InlineData(3, 4, 0, true)]       // an update brought newer firmware
    [InlineData(4, 4, 0, false)]      // up to date
    [InlineData(5, 4, 0, false)]      // an older app with a newer box
    [InlineData(3, 4, 4, false)]      // skipped
    [InlineData(3, 5, 4, true)]       // skipped the one before
    [InlineData(null, 4, 0, false)]   // the box has not answered
    [InlineData(3, null, 0, false)]   // the image is missing
    public void TheReminderComesOnlyWhenItHelps(int? box, int? image, int skipped, bool remind) =>
        Assert.Equal(remind, FirmwareVersion.Remind(box, image, skipped));
}
