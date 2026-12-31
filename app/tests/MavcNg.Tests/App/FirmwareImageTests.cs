using System.IO;
using System.Text.RegularExpressions;
using MavcNg.App.Services;
using MavcNg.Core.Protocol;

namespace MavcNg.Tests.App;

/// <summary>
/// The app flashes a ready-made image, and nothing builds it by itself. This catches one that was forgotten after the
/// protocol changed. A firmware change that keeps the protocol version is not noticed here.
/// </summary>
public class FirmwareImageTests
{
    private static string RepositoryRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "firmware", "include")))
            dir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(dir))
                ?? throw new DirectoryNotFoundException("The tests do not run inside the repository.");
        return dir;
    }

    [Fact]
    public void TheImageSpeaksTheProtocolOfTheFirmwareCode()
    {
        string root = RepositoryRoot();
        string code = File.ReadAllText(Path.Combine(root, "firmware", "include", "protocol.h"));
        Match reply = Regex.Match(code, "IDENTITY_REPLY = \"V,(\\d+)#\"");
        Assert.True(reply.Success, "IDENTITY_REPLY was not found in protocol.h");

        string image = Path.Combine(root, "app", "src", "MavcNg.App", "Firmware", Path.GetFileName(DeviceTools.FirmwareImage));
        string inImage = $"{FirmwareVersion.InImage(File.ReadAllBytes(image))}";
        Assert.True(inImage == reply.Groups[1].Value,
            $"The firmware code has protocol version {reply.Groups[1].Value}, the image in the app {inImage}. Run tools\\Build-Firmware.ps1 and commit the image.");
    }
}
