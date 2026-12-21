using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Sounds;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Analysis.Sounds;

/// <summary>
/// The sounds of a level as the sound list of the level settings window and <c>sounds.list</c> show them: each id once, from the first loaded catalog that holds it, the selected sounds
/// that no catalog holds named by the engine catalog, ordered by id and filtered by a part of the name in any case.
/// </summary>
[TestClass]
public class LevelSoundsTests
{
    private static readonly string s_folder = Path.Combine(Path.GetTempPath(), "te-level-sounds-" + Guid.NewGuid().ToString("N"));

    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [ClassCleanup]
    public static void DeleteFiles()
    {
        if (Directory.Exists(s_folder))
            Directory.Delete(s_folder, recursive: true);
    }

    [TestMethod]
    public void EachIdComesFromTheFirstLoadedCatalogThatHoldsIt_AndASelectedSoundThatNoCatalogHoldsIsNamedByTheEngine()
    {
        LevelSettings settings = Settings();

        IReadOnlyList<LevelSound> sounds = LevelSounds.Of(settings);

        CollectionAssert.AreEqual(new[] { 3, 5, 7, 9 }, sounds.Select(static sound => sound.Id).ToArray(), "Each id once, by id.");

        LevelSound door = sounds[0];
        Assert.AreEqual(("DOOR_OPEN", (int?)1, false), (door.Name, door.Catalog, door.Selected), "The id 3 of the second catalog is shadowed by the first loaded one; the catalog that failed to load counts for nothing.");
        Assert.AreSame(settings.SoundCatalogs[1].Sounds.SoundInfos[0], door.Info);

        LevelSound close = sounds[1];
        Assert.AreEqual(("door_close", (int?)2, true), (close.Name, close.Catalog, close.Selected));

        LevelSound missing = sounds[3];
        Assert.AreEqual((TrCatalog.GetOriginalSoundName(TRVersion.Game.TR4, 9), (int?)null, true), (missing.Name, missing.Catalog, missing.Selected), "A selected sound that no catalog holds keeps its engine name.");
        Assert.IsNull(missing.Info);
    }

    [TestMethod]
    public void TheFilterTakesAPartOfTheNameInAnyCase_TheSelectedSoundsThatNoCatalogHoldsIncluded()
    {
        LevelSettings settings = Settings();
        string engineName = TrCatalog.GetOriginalSoundName(TRVersion.Game.TR4, 9);

        CollectionAssert.AreEqual(new[] { 3, 5 }, LevelSounds.Of(settings, "DoOr").Select(static sound => sound.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 9 }, LevelSounds.Of(settings, engineName.ToLowerInvariant()).Select(static sound => sound.Id).ToArray());
        Assert.AreEqual(4, LevelSounds.Of(settings, string.Empty).Count, "An empty filter lists every sound.");
    }

    // A TR4 level with three catalogs: one whose file is missing, one with sounds 3 and 7, one with 3 again and 5, and the selected sounds 5 and 9, which no catalog holds.
    private static LevelSettings Settings()
    {
        Directory.CreateDirectory(s_folder);

        var settings = new LevelSettings { GameVersion = TRVersion.Game.TR4 };

        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, Path.Combine(s_folder, "missing.xml")));
        settings.SoundCatalogs.Add(Catalog(settings, "first.xml", (3, "DOOR_OPEN"), (7, "WATER_LOOP")));
        settings.SoundCatalogs.Add(Catalog(settings, "second.xml", (3, "OTHER_DOOR"), (5, "door_close")));
        settings.SelectedSounds.AddRange([5, 9]);

        Assert.IsNotNull(settings.SoundCatalogs[0].LoadException, "The first catalog has no file.");

        return settings;
    }

    private static ReferencedSoundCatalog Catalog(LevelSettings settings, string name, params (int Id, string Name)[] sounds)
    {
        string path = Path.Combine(s_folder, name);

        WadSounds.SaveToXml(path, new WadSounds(sounds.Select(static sound => new WadSoundInfo(sound.Id) { Name = sound.Name })));

        var catalog = new ReferencedSoundCatalog(settings, path);

        Assert.IsNull(catalog.LoadException, name + " loads.");

        return catalog;
    }
}
