using System.IO;
using TombLib.Workbench.Files;

namespace TombLib.Workbench.Tests.Files;

/// <summary>
/// Two paths lead to the same file in every spelling and through links.
/// </summary>
[TestClass]
public class FilePathsTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "file-paths-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void AFileIsTheSame_InEverySpellingOfItsPath()
    {
        string level = Path.Combine(_folder, "Cellar.prj2");

        // The file need not exist.
        Assert.IsTrue(FilePaths.AreSameFile(level, Path.Combine(_folder, "Rooms", "..", "Cellar.prj2")));
        Assert.IsFalse(FilePaths.AreSameFile(level, Path.Combine(_folder, "Rooms", "Cellar.prj2")));
        Assert.IsFalse(FilePaths.AreSameFile(level, null));
        Assert.IsFalse(FilePaths.AreSameFile(null, null));
    }

    [TestMethod]
    public void AFileIsTheSame_ThroughALink()
    {
        string folder = Path.Combine(_folder, "Levels"), level = Path.Combine(folder, "Cellar.prj2");
        string folderLink = Path.Combine(_folder, "Link"), fileLink = Path.Combine(_folder, "Short.prj2");

        Directory.CreateDirectory(folder);
        File.WriteAllText(level, "level");
        File.WriteAllText(Path.Combine(folder, "Attic.prj2"), "level");

        try
        {
            _ = Directory.CreateSymbolicLink(folderLink, folder);
            _ = File.CreateSymbolicLink(fileLink, level);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            Assert.Inconclusive("This machine cannot make a symbolic link: " + exception.Message);
        }

        // Wine says that it has made them.
        if (!Directory.Exists(folderLink) || !File.Exists(fileLink))
            Assert.Inconclusive("This machine makes no symbolic links.");

        Assert.IsTrue(FilePaths.AreSameFile(level, Path.Combine(folderLink, "Cellar.prj2")));
        Assert.IsTrue(FilePaths.AreSameFile(fileLink, level));
        Assert.IsTrue(FilePaths.AreSameFile(Path.Combine(folderLink, "New.prj2"), Path.Combine(folder, "New.prj2")), "A file that is still to be written.");
        Assert.IsFalse(FilePaths.AreSameFile(level, Path.Combine(folderLink, "Attic.prj2")));
    }
}
