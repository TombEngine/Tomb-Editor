using System.IO;
using System.Text;
using TombLib.Wad;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

[TestClass]
public sealed class WadAnimationFilesTests
{
    private string _folder = string.Empty;
    private string _file = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Directory.CreateTempSubdirectory("te-anim-").FullName;
        _file = Path.Combine(_folder, "run.anim");
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void AnExportThatFailsKeepsTheOldFile()
    {
        byte[] old = Encoding.ASCII.GetBytes("old");
        File.WriteAllBytes(_file, old);

        // XML has no way to write this character, which shows only when the name is reached.
        Assert.IsFalse(WadAnimationFiles.WriteXml(new WadAnimation { Name = "Run\u0001" }, _file));

        CollectionAssert.AreEqual(old, File.ReadAllBytes(_file));
        CollectionAssert.AreEqual(new[] { _file }, Directory.GetFiles(_folder));
    }

    [TestMethod]
    public void AnExportReplacesALongerFileAsAWhole()
    {
        File.WriteAllText(_file, new string('x', 100_000));

        Assert.IsTrue(WadAnimationFiles.WriteXml(new WadAnimation { Name = "Run" }, _file));

        Assert.AreEqual("Run", WadAnimationFiles.ReadXml(_file).Name);
        Assert.AreEqual((byte)'<', File.ReadAllBytes(_file)[0], "The file has no byte order mark.");
        CollectionAssert.AreEqual(new[] { _file }, Directory.GetFiles(_folder));
    }
}
