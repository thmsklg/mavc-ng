using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MavcNg.Core.Protocol;

/// <summary>The protocol version of a knob box and of a firmware image, and whether the box should be flashed.</summary>
public static partial class FirmwareVersion
{
    [GeneratedRegex(@"V,(\d+)#")]
    private static partial Regex IdentityReply();

    /// <summary>The version an image will answer with. The reply is stored in it as plain text, so no number has to be kept up to date here.</summary>
    public static int? InImage(byte[] image)
    {
        Match reply = IdentityReply().Match(Encoding.Latin1.GetString(image));
        return reply.Success ? int.Parse(reply.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>True when the box runs older firmware than the image. False while either is unknown.</summary>
    public static bool IsOlder(int? box, int? image) => box < image;

    /// <summary>True when the user should be reminded: the box is older, and they have not skipped this image.</summary>
    public static bool Remind(int? box, int? image, int skipped) => IsOlder(box, image) && skipped < image;
}
