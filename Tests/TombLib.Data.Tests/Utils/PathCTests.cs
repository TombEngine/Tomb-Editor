using System.IO;
using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

[TestClass]
public sealed class PathCTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-paths-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow("Games/Tomb/Games/level", "Games/Tomb/Games/level/city.tga", "D:/city.tga", DisplayName = "The folder of the level lies in two folders of one name")]
    [DataRow("Tomb/maps", "Tomb/maps/Tomb/city.tga", "D:/Tomb/city.tga", DisplayName = "The folder of the file has the name of a folder of the level")]
    [DataRow("Tomb/maps", "Tomb/graphics/city.tga", "D:/graphics/city.tga", DisplayName = "No name comes twice")]
    public void AFileIsFoundBesideTheLevel(string levelFolder, string file, string missingFile)
    {
        string existing = Path.Combine(_folder, Path.Combine(file.Split('/')));

        Directory.CreateDirectory(Path.GetDirectoryName(existing) ?? _folder);
        Directory.CreateDirectory(Path.Combine(_folder, Path.Combine(levelFolder.Split('/'))));
        File.WriteAllText(existing, string.Empty);

        Assert.AreEqual(existing, PathC.TryFindFile(Path.Combine(_folder, Path.Combine(levelFolder.Split('/'))), missingFile, 3, 2));
    }
}
