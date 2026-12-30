using System.IO;
using MavcNg.App.Services;

namespace MavcNg.Tests.App;

public class FileExplorerTests
{
    [Fact]
    public void SelectsTheFileOrOpensItsFolder()
    {
        string folder = Directory.CreateTempSubdirectory("mavc ng, test ").FullName;
        string file = Path.Combine(folder, "config.json");
        try
        {
            Assert.Equal($"\"{folder}\"", FileExplorer.Arguments(file));
            File.WriteAllText(file, "{}");
            Assert.Equal($"/select,\"{file}\"", FileExplorer.Arguments(file));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
