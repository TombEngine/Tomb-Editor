using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// Saving a level, a wad and a sound catalog over an existing file: the file holds the bytes of the writer afterwards, and a save that cannot finish leaves the old file as it was. No
/// other file of the folder is touched, also not one with a name that a temporary file could have.
/// </summary>
[TestClass]
public class FileSaveTests
{
    private const string OldContent = "The old file.";

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-file-save-").FullName;

    [TestCleanup]
    public void DeleteFolder()
    {
        foreach (string file in Directory.GetFiles(_folder))
            File.SetAttributes(file, FileAttributes.Normal);

        Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    [DataRow("level.prj2")]
    [DataRow("wad.wad2")]
    [DataRow("sounds.xml")]
    public void ASaveReplacesItsFileAndNoOther(string name)
    {
        string file = WriteOld(name);
        string neighbour = WriteOld(name + ".tmp");

        Save(file);

        CollectionAssert.AreEqual(Written(name), File.ReadAllBytes(file));
        Assert.AreEqual(OldContent, File.ReadAllText(neighbour));
        CollectionAssert.AreEquivalent(new[] { file, neighbour }, Directory.GetFileSystemEntries(_folder));
    }

    [TestMethod]
    [DataRow("level.prj2")]
    [DataRow("wad.wad2")]
    [DataRow("sounds.xml")]
    public void ASaveOverAReadOnlyFileIsRefused(string name)
    {
        string file = WriteOld(name);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        Assert.ThrowsException<UnauthorizedAccessException>(() => Save(file));

        Assert.AreEqual(OldContent, File.ReadAllText(file));
        CollectionAssert.AreEqual(new[] { file }, Directory.GetFileSystemEntries(_folder));
    }

    // XML cannot hold a control character, so the serializer stops at the second sound, after it wrote the first one.
    [TestMethod]
    public void ACatalogThatBreaksOffHalfwayKeepsTheOldFile()
    {
        string file = WriteOld("sounds.xml");
        var sounds = new WadSounds([new WadSoundInfo(1) { Name = new string('A', 100000) }, new WadSoundInfo(2) { Name = "\u0001" }]);

        Assert.ThrowsException<InvalidOperationException>(() => WadSounds.SaveToXml(file, sounds));

        Assert.AreEqual(OldContent, File.ReadAllText(file));
        CollectionAssert.AreEqual(new[] { file }, Directory.GetFileSystemEntries(_folder));
    }

    private string WriteOld(string name)
    {
        string file = Path.Combine(_folder, name);
        File.WriteAllText(file, OldContent);

        return file;
    }

    private static void Save(string file)
    {
        switch (Path.GetExtension(file))
        {
            case ".prj2":
                Prj2Writer.SaveToPrj2(file, Level.CreateSimpleLevel());
                break;
            case ".wad2":
                Wad2Writer.SaveToFile(MakeWad(), file);
                break;
            default:
                WadSounds.SaveToXml(file, Sounds());
                break;
        }
    }

    private static byte[] Written(string name)
    {
        using var stream = new MemoryStream();

        switch (Path.GetExtension(name))
        {
            case ".prj2":
                Prj2Writer.SaveToPrj2(stream, Level.CreateSimpleLevel());
                break;
            case ".wad2":
                Wad2Writer.SaveToStream(MakeWad(), stream);
                break;
            default:
                TombLib.Utils.XmlUtils.WriteXmlFile(stream, Sounds());
                break;
        }

        return stream.ToArray();
    }

    // A wad holds the time at which it was made.
    private static Wad2 MakeWad()
        => new() { GameVersion = TRVersion.Game.TR4, Timestamp = new DateTime(2026, 12, 29, 10, 20, 30) };

    private static WadSounds Sounds()
        => new([new WadSoundInfo(3) { Name = "ONE" }, new WadSoundInfo(5) { Name = "TWO" }]);
}
