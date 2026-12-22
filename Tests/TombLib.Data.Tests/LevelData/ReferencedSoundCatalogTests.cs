using System.IO;
using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// A sound catalog in the text format that another program holds open: it is read when the other program allows it, and otherwise the catalog says why it could not be read.
/// </summary>
[TestClass]
public sealed class ReferencedSoundCatalogTests
{
    private string _folder = string.Empty;

    private string File => Path.Combine(_folder, "sounds.txt");

    [TestInitialize]
    public void CreateFile()
    {
        _folder = Directory.CreateTempSubdirectory("te-sounds-").FullName;
        System.IO.File.WriteAllText(File, "LARA_FOOTSTEPS: foot1 foot2 VOL60\nLARA_NO: lara_no VOL90\n");
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void ACatalogThatCannotBeReadSaysWhy_AndTheLevelHasNoSoundsOfIt()
    {
        using var locked = new FileStream(File, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        LevelSettings settings = CreateSettings();

        Assert.IsInstanceOfType(settings.SoundCatalogs[0].LoadException, typeof(IOException));
        Assert.IsNull(settings.SoundCatalogs[0].Sounds);
        Assert.AreEqual(0, settings.GlobalSoundMap.Count);
    }

    [TestMethod]
    [DataRow(FileAccess.Read)]
    [DataRow(FileAccess.ReadWrite)]
    public void ACatalogThatAnotherProgramHasOpenIsReadWhenItAllowsThat(FileAccess access)
    {
        using var open = new FileStream(File, FileMode.Open, access, FileShare.ReadWrite);
        LevelSettings settings = CreateSettings();

        Assert.IsNull(settings.SoundCatalogs[0].LoadException);
        CollectionAssert.AreEqual(new[] { "LARA_FOOTSTEPS", "LARA_NO" }, settings.GlobalSoundMap.Select(static sound => sound.Name).ToArray());
    }

    private LevelSettings CreateSettings()
    {
        var settings = new LevelSettings();

        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, File));

        return settings;
    }
}
