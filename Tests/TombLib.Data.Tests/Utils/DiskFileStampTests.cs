using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

[TestClass]
public class DiskFileStampTests
{
    private string _folder = string.Empty;
    private string _file = string.Empty;
    private string _link = string.Empty;

    [TestInitialize]
    public void CreateFile()
    {
        _folder = Directory.CreateTempSubdirectory("te-stamp-").FullName;
        _file = Path.Combine(_folder, "Cellar.wad2");
        _link = Path.Combine(_folder, "Short.wad2");

        File.WriteAllText(_file, "first");
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public void AFileBehindALink_IsTheSameFileByBothPaths()
    {
        TestLinks.Create(_link, _file);
        AssertSameFile();
    }

    [TestMethod]
    public void AFileBehindALinkToALink_IsTheSameFileByBothPaths()
    {
        string between = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Links")).FullName, "Between.wad2");

        TestLinks.Create(between, Path.Combine("..", "Cellar.wad2"));
        TestLinks.Create(_link, between);
        AssertSameFile();
    }

    [TestMethod]
    public void AFileBehindALinkToAShare_IsTheSameFileByBothPaths()
    {
        TestLinks.Create(_link, TestLinks.GetSharePath(_file));
        AssertSameFile();
    }

    [TestMethod]
    public void ALinkWhoseFileIsGone_HoldsNothing()
    {
        TestLinks.Create(_link, _file);

        DiskFileStamp known = DiskFileStamp.Read(_link);

        File.Delete(_file);

        Assert.IsFalse(DiskFileStamp.IsChanged(_link, known));
        Assert.IsFalse(DiskFileStamp.IsChanged(_link, null));
        Assert.ThrowsException<FileNotFoundException>(() => DiskFileStamp.Read(_link));
    }

    [TestMethod]
    public void ALinkWhoseFolderIsGone_HoldsNothing()
    {
        TestLinks.Create(_link, Path.Combine(_folder, "missing", "Cellar.wad2"));

        Assert.IsFalse(DiskFileStamp.IsChanged(_link, null));
    }

    [TestMethod]
    public void LinksInACircle_CountAsChanged()
    {
        string other = Path.Combine(_folder, "Other.wad2");

        TestLinks.Create(_link, other);
        TestLinks.Create(other, _link);

        Assert.IsTrue(DiskFileStamp.IsChanged(_link, DiskFileStamp.Read(_file)));
        Assert.ThrowsException<IOException>(() => DiskFileStamp.Read(_link));
    }

    [TestMethod]
    public void AFileOrAFolderThatIsNotThere_HoldsNothing()
    {
        foreach (string path in new[] { _folder, _link, Path.Combine(_folder, "missing", "Cellar.wad2") })
        {
            Assert.IsFalse(DiskFileStamp.IsChanged(path, null), path);
            Assert.ThrowsException<FileNotFoundException>(() => DiskFileStamp.Read(path), path);
        }
    }

    // A virus scanner or a program that copies files may have the file right after a save.
    [TestMethod]
    public void AFileThatAnotherProgramHoldsAlone_CanStillBeCompared()
    {
        DiskFileStamp known = DiskFileStamp.Read(_file);

        using var held = new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.AreEqual(known, DiskFileStamp.Read(_file));
        Assert.IsFalse(DiskFileStamp.IsChanged(_file, known));
        Assert.IsTrue(DiskFileStamp.IsChanged(_file, null));
    }

    // The file and the link lead to the same stamp, and a change of the file is seen through the link.
    private void AssertSameFile()
    {
        Assert.IsFalse(DiskFileStamp.IsChanged(_link, DiskFileStamp.Read(_file)));
        Assert.IsFalse(DiskFileStamp.IsChanged(_file, DiskFileStamp.Read(_link)));

        DiskFileStamp known = DiskFileStamp.Read(_link);

        Assert.AreEqual(_link, known.Path);
        File.WriteAllText(_file, "something else");
        Assert.IsTrue(DiskFileStamp.IsChanged(_link, known));
    }
}
