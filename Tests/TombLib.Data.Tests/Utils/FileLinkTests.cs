using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

[TestClass]
public class FileLinkTests
{
    // What .NET gives on Windows for the target of a link: "\\?\UNC\nas\tomb\Common.wad2" without its first four characters.
    [TestMethod]
    public void ATargetOnAShare_BecomesThePathOfTheShare()
        => Assert.AreEqual(@"\\nas\tomb\Common.wad2", FileLink.GetPath(new FileInfo(@"UNC\nas\tomb\Common.wad2")));

    [TestMethod]
    public void ATargetOnADrive_StaysAsItIs()
    {
        string file = Path.Combine(Path.GetTempPath(), "UNC", "Common.wad2");

        Assert.AreEqual(file, FileLink.GetPath(new FileInfo(file)));
    }

    [TestMethod]
    public void APathThatIsNoLink_IsGivenBackAsItIs()
    {
        foreach (string path in new[] { "missing.wad2", Path.Combine("..", "missing.wad2"), Path.GetTempPath() })
            Assert.AreEqual(path, FileLink.Resolve(path));
    }
}
