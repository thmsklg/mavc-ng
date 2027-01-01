using MavcNg.App.Services;
using Microsoft.Win32;

namespace MavcNg.Tests.App;

public class InstalledEntryTests
{
    [Theory]
    [InlineData(@"C:\Apps\MAVC-NG", "2.1.0")]   // the installed copy, after an update
    [InlineData(@"C:\Unpacked\MAVC-NG", "2.0.0")]   // a copy from the zip
    public void OnlyTheInstalledCopyCorrectsItsVersion(string folder, string expected)
    {
        string path = $@"Software\MAVC-NG-test-{Guid.NewGuid():N}";
        using RegistryKey entry = Registry.CurrentUser.CreateSubKey(path);
        try
        {
            entry.SetValue("InstallLocation", @"C:\Apps\MAVC-NG\");
            entry.SetValue("DisplayVersion", "2.0.0");
            InstalledEntry.Refresh(entry, folder, "2.1.0");
            Assert.Equal(expected, entry.GetValue("DisplayVersion"));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(path); }
    }
}
